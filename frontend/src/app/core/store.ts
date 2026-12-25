import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Channel, Idea, NewIdea, Script, Video, VideoPatch } from './models';
import { Toast } from './toast';

const DRAFTS_KEY = 'xuong-kenh-ban-nhap';
const RETRY_MS = 10_000;

const DEFAULT_CHANNEL: Channel = {
  id: '',
  name: '',
  angle: '',
  postDays: [2, 4, 0],
  postTime: '19:00:00',
  pace: 3.5,
  ttsVoice: '',
  ttsRate: 1,
};

type SaveState = 'loading' | 'offline' | 'saving' | 'failed' | 'saved';

/** Trạng thái dùng chung. Sửa video hiện ngay trên màn hình rồi mới lưu về máy chủ. */
@Injectable({ providedIn: 'root' })
export class Store {
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly ideas = signal<Idea[]>([]);
  readonly scripts = signal<Script[]>([]);
  readonly scriptIds = signal<ReadonlySet<string>>(new Set());
  readonly channel = signal<Channel>(DEFAULT_CHANNEL);
  private readonly videoList = signal<Video[]>([]);
  private readonly pending = signal<ReadonlySet<string>>(new Set());
  private readonly busy = signal<ReadonlySet<string>>(new Set());
  private readonly failed = signal(false);
  private readonly channelDirty = signal(false);
  readonly loaded = signal(false);
  private readonly loadFailed = signal(false);

  readonly videos = computed(() =>
    [...this.videoList()].sort(
      (a, b) =>
        (a.publishDate ?? '9999').localeCompare(b.publishDate ?? '9999') ||
        a.createdAt.localeCompare(b.createdAt),
    ),
  );
  readonly usedIdeaIds = computed(() => new Set(this.videoList().map((x) => x.ideaId)));

  readonly saveState = computed<SaveState>(() => {
    if (this.loadFailed()) return 'offline';
    if (!this.loaded()) return 'loading';
    if (this.failed()) return 'failed';
    return this.pending().size || this.busy().size || this.channelDirty() ? 'saving' : 'saved';
  });

  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();
  private channelTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) void this.flushAll(true);
    });
    window.addEventListener('online', () => this.retry());
  }

  async load() {
    try {
      const [ideas, scripts, scriptIds, videos, channels] = await Promise.all([
        firstValueFrom(this.api.ideas()),
        firstValueFrom(this.api.scripts()),
        firstValueFrom(this.api.scriptIds()),
        firstValueFrom(this.api.videos()),
        firstValueFrom(this.api.channels()),
      ]);
      this.ideas.set(ideas);
      this.scripts.set(scripts);
      this.scriptIds.set(new Set(scriptIds));
      this.channel.set(channels[0]);
      this.videoList.set(videos);
      this.loadFailed.set(false);
      this.loaded.set(true);
      this.restoreDrafts();
    } catch {
      // Lúc mới bật Docker, API cần vài giây để tạo database.
      this.loadFailed.set(true);
      setTimeout(() => this.loaded() || void this.load(), 5000);
    }
  }

  retry() {
    if (!this.loaded()) return void this.load();
    if (!this.failed()) return;
    this.failed.set(false);
    void this.flushAll();
  }

  /* ---------- video ---------- */

  video = (id: string) => this.videoList().find((x) => x.id === id);

  /** wait là số mili giây chờ gõ xong rồi mới lưu. */
  edit(id: string, patch: VideoPatch, wait = 700) {
    if (!this.video(id)) return;
    this.replace(id, (v) => ({ ...v, ...patch }));
    this.pending.update((s) => new Set(s).add(id));
    this.keepDrafts();
    clearTimeout(this.timers.get(id));
    this.timers.set(
      id,
      setTimeout(() => void this.flush(id), wait),
    );
  }

  async createVideo(ideaId?: string): Promise<Video | null> {
    const video = await this.attempt(() =>
      firstValueFrom(this.api.createVideo(this.channel().id, ideaId)),
    );
    if (!video) return null;
    this.put(video);
    void this.refreshScripts();
    return video;
  }

  async deleteVideo(id: string) {
    await this.flush(id);
    if ((await this.attempt(() => firstValueFrom(this.api.deleteVideo(id)))) === null) return false;
    this.forget(id);
    void this.refreshScripts();
    return true;
  }

  async restoreVideo(id: string) {
    const video = await this.attempt(() => firstValueFrom(this.api.restoreVideo(id)));
    if (video) this.put(video);
    void this.refreshScripts();
  }

  /** Thay bằng bản máy chủ vừa trả về, ví dụ sau khi Claude viết xong. */
  put(video: Video) {
    this.videoList.update((l) => [...l.filter((x) => x.id !== video.id), video]);
  }

  async schedule(from: string, includeScripts: boolean) {
    await this.flushAll();
    const result = await this.attempt(() =>
      firstValueFrom(this.api.schedule(this.channel().id, from, includeScripts)),
    );
    if (result) await this.refreshVideos();
    return result;
  }

  async undoSchedule(result: { created: string[]; scheduled: string[] }) {
    await this.flushAll();
    await this.attempt(() => firstValueFrom(this.api.undoSchedule(result)));
    await this.refreshVideos();
  }

  async flushAll(keepalive = false) {
    this.flushChannel();
    await Promise.all([...this.pending()].map((id) => this.flush(id, keepalive)));
  }

  /** Lưu lần lượt từng video. Gõ tiếp trong lúc đang lưu thì lưu thêm lượt nữa. */
  async flush(id: string, keepalive = false): Promise<void> {
    clearTimeout(this.timers.get(id));
    const sent = this.video(id);
    if (!sent || !this.pending().has(id) || this.busy().has(id)) return;

    this.pending.update((s) => without(s, id));
    this.busy.update((s) => new Set(s).add(id));
    let again = false;
    try {
      const saved = await firstValueFrom(this.api.updateVideo(sent, keepalive));
      // Giữ nguyên chữ đang gõ, chỉ nhận số phiên bản mới.
      this.replace(id, (v) => ({ ...v, version: saved.version, updatedAt: saved.updatedAt }));
      this.failed.set(false);
      again = this.pending().has(id);
    } catch (e) {
      const status = e instanceof HttpErrorResponse ? e.status : 0;
      if (status === 409) this.resolveConflict(id, (e as HttpErrorResponse).error as Video);
      else if (status === 404) {
        this.forget(id);
        this.toast.show('Video này đã bị xóa ở máy khác');
      } else {
        this.pending.update((s) => new Set(s).add(id));
        this.failed.set(true);
        setTimeout(() => this.retry(), RETRY_MS);
      }
    } finally {
      this.busy.update((s) => without(s, id));
      this.keepDrafts();
    }
    if (again) await this.flush(id);
  }

  /** Máy khác sửa trước: lấy bản đó, vẫn cho lấy lại chữ vừa gõ ở đây. */
  private resolveConflict(id: string, server: Video) {
    const mine = this.video(id);
    this.pending.update((s) => without(s, id));
    this.put(server);
    if (!mine) return;
    this.toast.show('Video vừa được sửa ở máy khác, đang hiện bản đó', 'Dùng bản của tôi', () => {
      const { title, stage, publishDate, scenes, caption, tags, facts, sources } = mine;
      const { aiDraft, credits, doneChecks, posts, hookType } = mine;
      this.edit(
        id,
        {
          title,
          stage,
          publishDate,
          scenes,
          caption,
          tags,
          facts,
          sources,
          aiDraft,
          credits,
          doneChecks,
          posts,
          hookType,
        },
        0,
      );
    });
  }

  private replace(id: string, change: (v: Video) => Video) {
    this.videoList.update((l) => l.map((x) => (x.id === id ? change(x) : x)));
  }

  private forget(id: string) {
    clearTimeout(this.timers.get(id));
    this.pending.update((s) => without(s, id));
    this.videoList.update((l) => l.filter((x) => x.id !== id));
    this.keepDrafts();
  }

  private async refreshVideos() {
    const videos = await this.attempt(() => firstValueFrom(this.api.videos()));
    if (videos) this.videoList.set(videos);
    await this.refreshScripts();
  }

  private async refreshScripts() {
    const scripts = await this.attempt(() => firstValueFrom(this.api.scripts()));
    if (scripts) this.scripts.set(scripts);
  }

  /** Bản chưa lưu nằm tạm trong trình duyệt, phòng khi mất mạng rồi tắt máy. */
  private keepDrafts() {
    const waiting = new Set([...this.pending(), ...this.busy()]);
    try {
      if (waiting.size)
        localStorage.setItem(
          DRAFTS_KEY,
          JSON.stringify(this.videoList().filter((x) => waiting.has(x.id))),
        );
      else localStorage.removeItem(DRAFTS_KEY);
    } catch {
      // Trình duyệt chặn bộ nhớ tạm thì vẫn lưu về máy chủ như thường.
    }
  }

  private restoreDrafts() {
    let drafts: Video[] = [];
    try {
      drafts = JSON.parse(localStorage.getItem(DRAFTS_KEY) ?? '[]') as Video[];
    } catch {
      return;
    }
    for (const draft of drafts) {
      if (!this.video(draft.id)) continue;
      this.put(draft);
      this.edit(draft.id, {}, 0);
    }
  }

  /* ---------- ý tưởng ---------- */

  async addIdea(idea: NewIdea) {
    const saved = await this.attempt(() => firstValueFrom(this.api.addIdea(idea)));
    if (saved) this.addIdeas([saved]);
    return saved;
  }

  addIdeas(ideas: Idea[]) {
    this.ideas.update((l) => [...ideas, ...l]);
  }

  async checkIdea(id: string) {
    await this.flushAll();
    const saved = await this.attempt(() => firstValueFrom(this.api.checkIdea(id)));
    if (!saved) return;
    this.ideas.update((l) => l.map((x) => (x.id === id ? saved : x)));
    await this.refreshVideos();
  }

  async deleteIdea(id: string) {
    if ((await this.attempt(() => firstValueFrom(this.api.deleteIdea(id)))) === null) return false;
    this.ideas.update((l) => l.filter((x) => x.id !== id));
    return true;
  }

  async restoreIdea(id: string) {
    const saved = await this.attempt(() => firstValueFrom(this.api.restoreIdea(id)));
    if (saved) this.addIdeas([saved]);
  }

  /* ---------- kênh ---------- */

  editChannel(patch: Partial<Channel>) {
    this.channel.update((c) => ({ ...c, ...patch }));
    this.channelDirty.set(true);
    clearTimeout(this.channelTimer);
    this.channelTimer = setTimeout(() => this.flushChannel(), 700);
  }

  private flushChannel() {
    if (!this.channelDirty()) return;
    clearTimeout(this.channelTimer);
    const sent = this.channel();
    this.api.saveChannel(sent).subscribe({
      next: () => {
        this.failed.set(false);
        if (this.channel() === sent) this.channelDirty.set(false);
      },
      error: () => {
        this.failed.set(true);
        setTimeout(() => this.retry(), RETRY_MS);
      },
    });
  }

  /** Chạy một lệnh, lỗi thì báo và trả về null. Lệnh không có dữ liệu trả về undefined. */
  private async attempt<T>(run: () => Promise<T>): Promise<T | null> {
    try {
      return (await run()) ?? (undefined as T);
    } catch (e) {
      const status = e instanceof HttpErrorResponse ? e.status : 0;
      this.toast.show(
        status === 0 || status >= 502
          ? 'Không nối được tới máy chủ, bạn thử lại nhé'
          : 'Chưa làm được, bạn thử lại nhé',
      );
      return null;
    }
  }
}

function without(set: ReadonlySet<string>, id: string): ReadonlySet<string> {
  const copy = new Set(set);
  copy.delete(id);
  return copy;
}

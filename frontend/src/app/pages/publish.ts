import { DatePipe } from '@angular/common';
import { HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { Component, computed, DestroyRef, effect, inject, input, signal, WritableSignal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { CHECKS } from '../core/catalog';
import { Claims } from '../core/claims';
import { Clipboard } from '../core/clipboard';
import { Jobs } from '../core/jobs';
import { Account, Edit, Publication, PublishMode, Render } from '../core/models';
import { captionOf } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';

type ShareStep = 'idle' | 'downloading' | 'ready' | 'sharing';

const FULL_WEEKDAYS = ['Chủ nhật', 'thứ Hai', 'thứ Ba', 'thứ Tư', 'thứ Năm', 'thứ Sáu', 'thứ Bảy'];

@Component({
  selector: 'app-publish',
  imports: [RouterLink, DatePipe],
  templateUrl: './publish.html',
})
export class PublishPage {
  protected readonly store = inject(Store);
  protected readonly clipboard = inject(Clipboard);
  protected readonly jobs = inject(Jobs);
  protected readonly claims = inject(Claims);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly id = input.required<string>();
  protected readonly video = computed(() => this.store.video(this.id()));
  protected readonly captionOf = captionOf;
  protected readonly checks = CHECKS;

  protected readonly renders = signal<Render[]>([]);
  protected readonly finalRender = computed(() =>
    this.renders().find((x) => x.profile === 'final' && x.assetId !== null) ?? null,
  );

  constructor() {
    effect(() => void this.loadRenders(this.id()));
    effect(() => void this.loadYouTubeState(this.id()));
    effect(() => void this.loadEdit(this.id()));
    effect(() => void this.claims.load(this.id()));
    inject(DestroyRef).onDestroy(() => clearInterval(this.pollTimer));
  }

  private async loadRenders(videoId: string) {
    try {
      this.renders.set(await firstValueFrom(this.api.renders(videoId)));
    } catch {
      this.toast.show('Chưa lấy được danh sách bản xuất');
    }
  }

  /* ---------- YouTube ---------- */

  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly youTubeAccount = computed(() => this.accounts()?.find((x) => x.platform === 'youTube'));

  protected readonly publications = signal<Publication[]>([]);
  /** Lần đăng YouTube đang còn tác dụng: chưa hủy, chưa lỗi — chỉ một cái nhờ ux_publications_active. */
  protected readonly activeYouTube = computed(() =>
    this.publications().find((x) => x.platform === 'youTube' && x.status !== 'failed' && x.status !== 'canceled'),
  );
  protected readonly failedYouTube = computed(() =>
    this.publications().find((x) => x.platform === 'youTube' && x.status === 'failed'),
  );
  protected readonly youTubeJob = computed(() => {
    const pub = this.activeYouTube();
    if (!pub?.jobId) return undefined;
    return this.jobs.list().find((x) => x.id === pub.jobId);
  });

  protected readonly mode = signal<PublishMode>('schedule');
  protected readonly title = signal('');
  protected readonly description = signal('');
  protected readonly tagsText = signal('');
  protected readonly publishAt = signal('');
  protected readonly madeForKids = signal(false);
  protected readonly syntheticMedia = signal(false);
  protected readonly paidPromotion = signal(false);
  protected readonly confirming = signal(false);
  protected readonly publishBusy = signal(false);

  private pollTimer?: ReturnType<typeof setInterval>;

  private async loadYouTubeState(videoId: string) {
    const video = this.video();
    if (!video) return;
    try {
      const [accounts, pubs] = await Promise.all([
        firstValueFrom(this.api.accounts(video.channelId)),
        firstValueFrom(this.api.publications(videoId)),
      ]);
      this.accounts.set(accounts);
      this.publications.set(pubs);
    } catch {
      this.toast.show('Chưa lấy được tình trạng YouTube');
    }
    this.title.set(video.title);
    this.description.set(captionOf(video));
    this.tagsText.set(video.tags);
    this.publishAt.set(this.suggestedPublishAt());

    clearInterval(this.pollTimer);
    this.pollTimer = setInterval(() => void this.refreshPublications(videoId), 4000);
  }

  private async refreshPublications(videoId: string) {
    const pub = this.activeYouTube();
    if (!pub || pub.status === 'published') return;
    try {
      this.publications.set(await firstValueFrom(this.api.publications(videoId)));
    } catch {
      // thử lại ở lần quét sau
    }
  }

  /** Ngày hẹn của video + giờ đăng của kênh (Asia/Ho_Chi_Minh, không lệch giờ trong năm). */
  private suggestedPublishAt(): string {
    const video = this.video();
    const date = video?.publishDate ?? new Date().toISOString().slice(0, 10);
    const time = this.store.channel().postTime.slice(0, 5);
    return `${date}T${time}`;
  }

  /** `publishAt` là chuỗi "YYYY-MM-DDTHH:mm" của ô datetime-local, coi như giờ Việt Nam luôn (máy chạy một
   * mình ở Việt Nam) — không qua Date/múi giờ trình duyệt để khỏi lệch khi máy đặt múi giờ khác. */
  protected scheduleButtonText(): string {
    if (this.mode() === 'now') return 'Đăng ngay';
    const at = this.publishAt();
    if (!at) return 'Hẹn đăng';
    const [datePart, timePart] = at.split('T');
    const [y, m, d] = datePart.split('-').map(Number);
    const weekday = new Date(y, m - 1, d).getDay();
    return `Hẹn đăng ${timePart} ${FULL_WEEKDAYS[weekday]} ${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`;
  }

  protected openConfirm() {
    this.confirming.set(true);
  }

  protected closeConfirm() {
    this.confirming.set(false);
  }

  protected async confirmPublish() {
    const video = this.video();
    const render = this.finalRender();
    if (!video || !render?.id) return;
    this.publishBusy.set(true);
    try {
      const publishAtIso = this.mode() === 'schedule' ? new Date(`${this.publishAt()}:00+07:00`).toISOString() : null;
      const pub = await firstValueFrom(
        this.api.publish(video.id, {
          platform: 'youTube',
          mode: this.mode(),
          renderId: render.id,
          title: this.title().trim(),
          description: this.description(),
          tags: this.tagsText().split(/[,\s]+/).map((x) => x.trim()).filter(Boolean),
          publishAt: publishAtIso,
          madeForKids: this.madeForKids(),
          syntheticMedia: this.syntheticMedia(),
          paidPromotion: this.paidPromotion(),
        }),
      );
      this.publications.update((list) => [pub, ...list]);
      this.confirming.set(false);
      this.toast.show('Đã xếp lịch đăng YouTube');
    } catch (e) {
      const title = e instanceof HttpErrorResponse ? e.error?.title ?? e.error : null;
      this.toast.show(typeof title === 'string' ? title : 'Chưa đăng được, bạn thử lại nhé');
    } finally {
      this.publishBusy.set(false);
    }
  }

  protected async cancelYouTube() {
    const pub = this.activeYouTube();
    if (!pub) return;
    this.publishBusy.set(true);
    try {
      const updated = await firstValueFrom(this.api.cancelPublication(pub.id));
      this.publications.update((list) => list.map((x) => (x.id === updated.id ? updated : x)));
      this.toast.show('Đã hủy lịch đăng YouTube');
    } catch (e) {
      const title = e instanceof HttpErrorResponse ? e.error?.title ?? e.error : null;
      this.toast.show(typeof title === 'string' ? title : 'Chưa hủy được, bạn thử lại nhé');
    } finally {
      this.publishBusy.set(false);
    }
  }

  protected async retryYouTube() {
    const pub = this.failedYouTube();
    if (!pub) return;
    this.publishBusy.set(true);
    try {
      const updated = await firstValueFrom(this.api.retryPublication(pub.id));
      this.publications.update((list) => list.map((x) => (x.id === updated.id ? updated : x)));
      this.toast.show('Đã xếp đăng lại');
    } catch {
      this.toast.show('Chưa đăng lại được, bạn thử lại nhé');
    } finally {
      this.publishBusy.set(false);
    }
  }

  protected toggleCheck(check: string, on: boolean) {
    const video = this.video();
    if (!video) return;
    if (check === 'loai' && video.speciesId) return; // tự tính theo clip đã xác nhận, không tích tay được
    if (check === 'sai' && this.claims.items().length > 0) return; // tự tính theo kiểm chứng, không tích tay được
    const others = video.doneChecks.filter((x) => x !== check);
    this.store.edit(video.id, { doneChecks: on ? [...others, check] : others });
  }

  /* ---------- "loai" tự đạt theo clip đã xác nhận khi video có loài (prompt 16 mục 7) ---------- */

  protected readonly edit = signal<Edit | null>(null);

  private async loadEdit(videoId: string) {
    try {
      this.edit.set(await firstValueFrom(this.api.edit(videoId)));
    } catch {
      // Chỉ ảnh hưởng tới việc hiện mục "loai" tự động, không chặn phần còn lại của trang.
    }
  }

  protected readonly loaiChecked = computed(() => {
    const video = this.video();
    if (!video?.speciesId) return video?.doneChecks.includes('loai') ?? false;
    const clips = (this.edit()?.scenes ?? []).flatMap((s) => s.clips);
    return clips.length > 0 && clips.every((c) => c.speciesOk);
  });

  /* ---------- "sai" tự đạt theo kiểm chứng khi video đã kiểm chứng lần nào (prompt 18 mục 10) ---------- */

  protected readonly saiChecked = computed(() => {
    const video = this.video();
    const items = this.claims.items();
    if (items.length === 0) return video?.doneChecks.includes('sai') ?? false;
    return items.every((c) => !c.isStale && ((c.verdict === 'supported' && c.quoteFound) || c.isAccepted));
  });

  /* ---------- gửi sang TikTok: bấm lần 1 tải tệp, lần 2 mới mở bảng chia sẻ ---------- */

  protected readonly shareStep = signal<ShareStep>('idle');
  protected readonly downloadPercent = signal(0);
  private file: File | null = null;

  protected get canShareFiles(): boolean {
    return typeof navigator.canShare === 'function' && typeof navigator.share === 'function';
  }

  protected async downloadForShare() {
    const render = this.finalRender();
    if (!render?.assetId) return;
    this.shareStep.set('downloading');
    this.downloadPercent.set(0);
    try {
      const events = this.api.downloadRenderFile(render.assetId);
      let blob: Blob | null = null;
      await new Promise<void>((resolve, reject) => {
        events.subscribe({
          next: (event) => {
            if (event.type === HttpEventType.DownloadProgress && event.total) {
              this.downloadPercent.set(Math.round((event.loaded / event.total) * 100));
            } else if (event.type === HttpEventType.Response) {
              blob = event.body;
            }
          },
          error: reject,
          complete: resolve,
        });
      });
      if (!blob) throw new Error('Không có dữ liệu');
      this.file = new File([blob], `${this.id()}.mp4`, { type: 'video/mp4' });
      this.shareStep.set('ready');
    } catch {
      this.toast.show('Chưa tải được video, bạn thử lại nhé');
      this.shareStep.set('idle');
    }
  }

  /** Phải gọi ngay trong một lần bấm thật của người dùng, không qua await nào trước đó. */
  protected async shareToTikTok() {
    const file = this.file;
    const video = this.video();
    if (!file || !video) return;
    if (!this.canShareFiles || !navigator.canShare({ files: [file] })) {
      this.toast.show('Máy này không mở được bảng chia sẻ, bạn tải tệp về rồi tự mở trong TikTok nhé');
      return;
    }
    this.clipboard.copy(captionOf(video), 'mô tả');
    this.shareStep.set('sharing');
    try {
      await navigator.share({ files: [file] });
    } catch (e) {
      if (!(e instanceof DOMException) || e.name !== 'AbortError') {
        this.toast.show('Chưa chia sẻ được, bạn thử lại nhé');
      }
    } finally {
      this.shareStep.set('ready');
    }
  }

  protected get downloadUrl(): string | null {
    return this.file ? URL.createObjectURL(this.file) : null;
  }

  /* ---------- đã đăng xong chưa ---------- */

  protected readonly tikTokLink = signal('');
  protected readonly youTubeLink = signal('');

  protected saveTikTokLink() {
    this.saveLegacyLink('tikTok', this.tikTokLink);
  }

  /** Video cũ đăng trước khi có app, dán lại link YouTube để SyncMetrics tự theo dõi (prompt 19 mục 4). */
  protected saveYouTubeLink() {
    this.saveLegacyLink('youTube', this.youTubeLink);
  }

  /** Chỉ gửi platform/url — publishedAt do máy chủ tự gán lần đầu có link (docs/04 mục 4), số liệu
   * (views..) không gửi vì từ prompt 19 chỉ MetricsWriter mới ghi được, gửi lên cũng bị bỏ qua. */
  private saveLegacyLink(platform: 'tikTok' | 'youTube', linkInput: WritableSignal<string>) {
    const url = linkInput().trim();
    const video = this.video();
    if (!url || !video) return;
    const others = video.posts.filter((x) => x.platform !== platform);
    const post = video.posts.find((x) => x.platform === platform);
    this.store.edit(video.id, {
      posts: [...others, { platform, url, views: post?.views ?? null, retention: post?.retention ?? null,
        likes: post?.likes ?? null, newFollowers: post?.newFollowers ?? null, publishedAt: post?.publishedAt ?? null }],
      stage: video.stage === 'posted' ? video.stage : 'posted',
    });
    linkInput.set('');
    this.toast.show('Đã ghi link, video chuyển sang Đã đăng');
  }

  protected readonly calendarUrl = computed(() => this.api.calendarUrl(this.id()));
}

import {
  Component,
  computed,
  effect,
  ElementRef,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { Assistant } from '../core/assistant';
import { LICENSES, PLATFORMS, STAGES, stageIndex } from '../core/catalog';
import { Claims } from '../core/claims';
import { Clipboard } from '../core/clipboard';
import { dayText } from '../core/dates';
import { newId } from '../core/id';
import { Claim, FootageCredit, Platform, Scene, Video, VideoPatch, VideoPost } from '../core/models';
import {
  countSyllables,
  creditWarning,
  fullScriptOf,
  narrationOf,
  onScreenTextOf,
  readingSeconds,
} from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { VideoActions } from '../core/video-actions';
import { VoiceTakes } from '../core/voice-takes';
import { FootageLinks } from '../shared/footage-links';
import { SourceList } from '../shared/source-list';
import { Teleprompter } from '../shared/teleprompter';

type Metric = 'views' | 'retention' | 'likes' | 'newFollowers';

const emptyScene = (): Scene => ({ id: newId(), narration: '', onScreenText: '', footage: '', keyword: '' });

@Component({
  selector: 'app-video-editor',
  imports: [RouterLink, FootageLinks, SourceList, Teleprompter],
  templateUrl: './video-editor.html',
})
export class VideoEditor {
  protected readonly store = inject(Store);
  protected readonly actions = inject(VideoActions);
  protected readonly clipboard = inject(Clipboard);
  protected readonly voiceTakes = inject(VoiceTakes);
  protected readonly claims = inject(Claims);
  private readonly api = inject(Api);
  private readonly assistant = inject(Assistant);
  private readonly toast = inject(Toast);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Lấy từ địa chỉ /video/:id. */
  readonly id = input.required<string>();
  protected readonly video = computed(() => this.store.video(this.id()));
  protected readonly sceneVoices = computed(() => this.voiceTakes.forVideo(this.id())());

  constructor() {
    effect(() => void this.voiceTakes.load(this.id()));
    effect(() => void this.claims.load(this.id()));
  }

  /* ---------- kiểm chứng (prompt 18) ---------- */

  protected readonly claimsSummary = computed(() => {
    const items = this.claims.items();
    if (items.length === 0) return null;
    const withSource = items.filter((x) => x.verdict === 'supported' && x.quoteFound).length;
    const missing = items.length - withSource;
    return `${withSource} câu có nguồn, ${missing} câu chưa thấy`;
  });

  protected verdictText(c: Claim): string {
    if (c.isStale) return 'Lời đã đổi, kiểm tra lại';
    if (c.quoteFound === null) return 'Chưa đối chiếu được';
    if (c.verdict === 'supported' && c.quoteFound) return 'Có nguồn';
    if (c.isAccepted) return 'Bạn đã chấp nhận';
    return c.verdict === 'wrong' ? 'Trái nguồn' : c.verdict === 'partial' ? 'Đúng một phần' : 'Chưa thấy nguồn';
  }

  protected async runVerify() {
    await this.claims.verify(this.id());
  }

  protected async acceptClaim(id: string) {
    await this.claims.accept(id);
  }

  protected readonly pastingUrl = signal<string | null>(null);
  protected readonly pasteText = signal('');

  protected startPaste(url: string) {
    this.pastingUrl.set(url);
    this.pasteText.set('');
  }

  protected async savePastedPage() {
    const url = this.pastingUrl();
    if (!url || !this.pasteText().trim()) return;
    await this.claims.savePage(this.id(), url, this.pasteText());
    this.pastingUrl.set(null);
  }

  protected readonly stages = STAGES;
  protected readonly licenses = LICENSES;
  protected readonly platforms = Object.entries(PLATFORMS) as [Platform, string][];
  protected readonly metrics: { id: Metric; name: string; max?: number }[] = [
    { id: 'views', name: 'Lượt xem' },
    { id: 'retention', name: '% ở lại xem', max: 100 },
    { id: 'likes', name: 'Lượt thích' },
    { id: 'newFollowers', name: 'Người theo dõi mới' },
  ];
  protected readonly sections = [
    { id: 'kich-ban', name: 'Kịch bản' },
    { id: 'nguon-canh', name: 'Nguồn cảnh' },
    { id: 'dang', name: 'Đăng' },
    { id: 'so-lieu', name: 'Số liệu' },
    { id: 'du-kien', name: 'Dữ kiện' },
  ];

  protected readonly prompting = signal(false);
  /** Gợi ý của video khác thì bỏ khi chuyển trang. */
  protected readonly hooks = linkedSignal<string, string[]>({
    source: this.id,
    computation: () => [],
  });

  protected readonly stage = computed(() => stageIndex(this.video()?.stage ?? 'idea'));
  protected readonly narration = computed(() => narrationOf(this.video()?.scenes ?? []));
  protected readonly length = computed(() => {
    const text = this.narration();
    return `khoảng ${readingSeconds(text, this.store.channel().pace)} giây, ${countSyllables(text)} tiếng`;
  });
  protected readonly when = computed(() => {
    const date = this.video()?.publishDate;
    return date
      ? `${dayText(date)}, ${this.store.channel().postTime.slice(0, 5)}`
      : 'Chưa xếp ngày';
  });

  protected readonly fullScriptOf = fullScriptOf;
  protected readonly onScreenTextOf = onScreenTextOf;
  protected readonly creditWarning = creditWarning;

  protected edit(patch: VideoPatch, wait?: number) {
    this.store.edit(this.id(), patch, wait);
  }

  protected jump(section: string) {
    this.host.nativeElement.querySelector(`#${section}`)?.scrollIntoView({ block: 'start' });
  }

  /* ---------- cảnh ---------- */

  protected setScene(n: number, field: keyof Scene, value: string) {
    this.changeScenes((l) => l.map((s, i) => (i === n ? { ...s, [field]: value } : s)));
  }

  protected addScene() {
    this.changeScenes((l) => [...l, emptyScene()]);
    setTimeout(() => {
      const boxes = this.host.nativeElement.querySelectorAll<HTMLElement>('.scene .talk textarea');
      boxes[boxes.length - 1]?.focus();
    });
  }

  protected moveScene(n: number, step: 1 | -1) {
    this.changeScenes((l) => {
      const copy = [...l];
      copy.splice(n + step, 0, copy.splice(n, 1)[0]);
      return copy;
    });
  }

  protected removeScene(n: number) {
    const id = this.id();
    const scenes = this.video()?.scenes ?? [];
    this.changeScenes((l) => l.filter((_, i) => i !== n));
    this.toast.show('Đã xóa cảnh', 'Hoàn tác', () => this.store.edit(id, { scenes }, 0));
  }

  private changeScenes(change: (scenes: Scene[]) => Scene[]) {
    const video = this.video();
    if (video) this.edit({ scenes: change(video.scenes) });
  }

  /* ---------- nguồn cảnh, đăng, số liệu ---------- */

  protected addCredit() {
    this.changeCredits((l) => [...l, { link: '', author: '', license: LICENSES[0] }]);
  }

  protected setCredit(n: number, field: keyof FootageCredit, value: string) {
    this.changeCredits((l) => l.map((c, i) => (i === n ? { ...c, [field]: value } : c)));
  }

  protected removeCredit(n: number) {
    this.changeCredits((l) => l.filter((_, i) => i !== n));
  }

  private changeCredits(change: (credits: FootageCredit[]) => FootageCredit[]) {
    const video = this.video();
    if (video) this.edit({ credits: change(video.credits) });
  }

  protected post(platform: Platform): VideoPost {
    return (
      this.video()?.posts.find((x) => x.platform === platform) ?? {
        platform,
        url: '',
        views: null,
        retention: null,
        likes: null,
        newFollowers: null,
      }
    );
  }

  /** Số âm, số lẻ hay quá 100% thì bỏ qua, trình duyệt sẽ tô đỏ ô đó. */
  protected setMetric(platform: Platform, metric: Metric, input: HTMLInputElement) {
    if (!input.checkValidity()) return;
    this.setPost(platform, { [metric]: input.value === '' ? null : input.valueAsNumber });
  }

  protected setPost(platform: Platform, patch: Partial<VideoPost>) {
    const others = (this.video()?.posts ?? []).filter((x) => x.platform !== platform);
    this.edit({ posts: [...others, { ...this.post(platform), ...patch }] });
  }

  /* ---------- Claude ---------- */

  protected async writeScript(old: Video) {
    const result = await this.assistant.ask(
      { task: 'script', videoId: old.id },
      'Claude đang viết kịch bản…',
    );
    if (!result?.video) return;
    this.store.put(result.video);
    this.toast.show('Kịch bản mới đã xong', 'Lấy lại bản cũ', () => {
      const { scenes, caption, tags, facts, sources, aiDraft } = old;
      this.store.edit(old.id, { scenes, caption, tags, facts, sources, aiDraft }, 0);
    });
  }

  protected async suggestHooks() {
    const id = this.id();
    const result = await this.assistant.ask(
      { task: 'hooks', videoId: id },
      'Claude đang nghĩ câu mở đầu…',
    );
    if (result?.hooks && this.id() === id) this.hooks.set(result.hooks);
  }

  protected useHook(hook: string) {
    const id = this.id();
    const scenes = this.video()?.scenes ?? [];
    this.changeScenes((l) =>
      l.length
        ? l.map((s, i) => (i ? s : { ...s, narration: hook }))
        : [{ ...emptyScene(), narration: hook }],
    );
    this.toast.show('Đã đổi câu mở đầu', 'Hoàn tác', () => this.store.edit(id, { scenes }, 0));
  }

  protected openPrompter() {
    if (this.narration()) this.prompting.set(true);
    else this.toast.show('Chưa có lời đọc');
  }

  /* ---------- giọng đọc ---------- */

  protected readonly recording = signal(false);

  protected openRecorder() {
    if (this.narration()) this.recording.set(true);
    else this.toast.show('Chưa có lời đọc');
  }

  protected readonly readingWithTts = signal(false);

  /** Đọc các cảnh chưa có giọng bằng giọng máy, không thay giọng người thật đã thu. */
  protected async readMissingWithTts() {
    const video = this.video();
    if (!video) return;
    if (!this.store.channel().ttsVoice) {
      this.toast.show('Chưa chọn giọng máy, vào Thiết lập chọn giọng trước nhé');
      return;
    }
    this.readingWithTts.set(true);
    try {
      const result = await firstValueFrom(this.api.ttsForVideo(video.id));
      this.toast.show(result.count > 0 ? `Đang đọc ${result.count} cảnh bằng giọng máy` : 'Mọi cảnh đã có giọng rồi');
    } catch {
      this.toast.show('Chưa gửi đọc được, bạn thử lại nhé');
    } finally {
      this.readingWithTts.set(false);
    }
  }

  protected closeRecorder() {
    this.recording.set(false);
    void this.voiceTakes.load(this.id());
  }

  protected selectedTake(sceneId: string) {
    return this.sceneVoices()
      .find((x) => x.sceneId === sceneId)
      ?.takes.find((x) => x.isSelected);
  }

  protected voiceStatus(sceneId: string): string {
    const take = this.selectedTake(sceneId);
    if (!take) return 'Chưa có giọng';
    if (take.status === 'processing') return 'Đang xử lý…';
    if (take.status === 'failed') return 'Giọng lỗi, thu lại nhé';
    const seconds = `${((take.durationMs ?? 0) / 1000).toFixed(1)} giây`;
    return take.isStale ? `${seconds}, lời đã đổi` : seconds;
  }

  protected readonly totalVoiceSeconds = computed(() => {
    const scenes = (this.video()?.scenes ?? []).filter((s) => s.narration.trim().length > 0);
    if (!scenes.length) return null;
    let total = 0;
    for (const scene of scenes) {
      const take = this.selectedTake(scene.id);
      if (!take || take.status !== 'ready' || take.durationMs == null) return null;
      total += take.durationMs;
    }
    return Math.round(total / 1000);
  });

  protected removeTake(takeId: string) {
    void this.voiceTakes.remove(this.id(), takeId);
  }
}

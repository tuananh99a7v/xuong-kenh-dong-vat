import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { LICENSES } from '../core/catalog';
import { MediaLibrary } from '../core/media';
import { FootageProviderStatus, FootageResult, Media, MediaKind, MediaPatch } from '../core/models';
import { fold } from '../core/script-text';
import { SpeciesLibrary } from '../core/species';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { FootageLinks } from '../shared/footage-links';

const KIND_BY_MIME: Record<string, MediaKind> = { video: 'video', image: 'image', audio: 'audio' };

@Component({
  selector: 'app-footage',
  imports: [FootageLinks, RouterLink],
  templateUrl: './footage.html',
})
export class Footage implements OnInit {
  protected readonly store = inject(Store);
  protected readonly library = inject(MediaLibrary);
  private readonly species = inject(SpeciesLibrary);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly licenses = LICENSES;
  protected readonly query = signal('');
  protected readonly tab = signal<'minh' | 'mang'>('minh');
  protected readonly dragOver = signal(false);

  private readonly queryParams = toSignal(this.route.queryParamMap);
  /** Có khi mở từ màn Dựng để chọn clip cho một cảnh. */
  protected readonly forVideo = computed(() => this.queryParams()?.get('forVideo'));
  protected readonly forScene = computed(() => this.queryParams()?.get('forScene'));
  protected readonly pickingClip = computed(() => !!this.forVideo() && !!this.forScene());

  /* ---------- tìm cảnh trong kho ngoài ---------- */

  protected readonly providers = signal<FootageProviderStatus[]>([]);
  protected readonly provider = signal<string>('Pexels');
  protected readonly orientation = signal<'' | 'landscape' | 'portrait'>('portrait');
  protected readonly results = signal<FootageResult[] | null>(null);
  protected readonly searching = signal(false);
  protected readonly importingIds = signal<ReadonlySet<string>>(new Set());

  constructor() {
    // Từ khóa điền sẵn từ keyword của cảnh khi đi từ màn Dựng, và mở thẳng thẻ "Tìm trên mạng".
    effect(() => {
      const keyword = this.queryParams()?.get('keyword');
      if (keyword) {
        this.query.set(keyword);
        this.tab.set('mang');
      }
    });
  }

  ngOnInit() {
    void this.library.load();
    void this.loadProviders();
    void this.species.load();
  }

  private async loadProviders() {
    try {
      const list = await firstValueFrom(this.api.footageProviders());
      this.providers.set(list);
      const current = list.find((x) => x.provider === this.provider());
      if (!current?.enabled) this.provider.set(list.find((x) => x.enabled)?.provider ?? this.provider());
    } catch {
      // Màn vẫn dùng được không có danh sách kho, chỉ là không biết kho nào đã có khóa.
    }
  }

  protected async search() {
    const q = this.query().trim();
    if (!q) return;
    this.searching.set(true);
    this.results.set(null);
    try {
      const results = await firstValueFrom(this.api.footageSearch(this.provider(), q, this.orientation() || null));
      this.results.set(results);
    } catch (e) {
      const detail = e instanceof HttpErrorResponse ? (e.error?.detail as string | undefined) : undefined;
      this.toast.show(detail ?? 'Chưa tìm được, bạn thử lại nhé');
      this.results.set([]);
    } finally {
      this.searching.set(false);
    }
  }

  protected async importResult(item: FootageResult) {
    this.importingIds.update((s) => new Set(s).add(item.externalId));
    try {
      const media = await firstValueFrom(this.api.importFootage(item.provider, item.externalId));
      void this.library.load();
      if (this.pickingClip()) {
        await this.useForClip(media);
      } else {
        this.toast.show('Đã lấy về, xem ở thẻ "Của tôi"');
      }
    } catch {
      this.toast.show('Chưa lấy về được, bạn thử lại nhé');
    } finally {
      this.importingIds.update((s) => {
        const next = new Set(s);
        next.delete(item.externalId);
        return next;
      });
    }
  }

  protected async useForClip(media: Media) {
    const videoId = this.forVideo();
    const sceneId = this.forScene();
    if (!videoId || !sceneId) return;
    try {
      const edit = await firstValueFrom(this.api.edit(videoId));
      const scene = edit.scenes.find((x) => x.sceneId === sceneId);
      const clips = scene?.clips ?? [];
      // Clip để trống độ dài phải đứng cuối; gán độ dài cụ thể cho clip cũ để không vi phạm thứ tự.
      const fixed = clips.map((c) => (c.durationMs === null ? { ...c, durationMs: 2000 } : c));
      const added = [...fixed, { assetId: media.id, inMs: 0, durationMs: 2000, fit: 'cover' as const, focusX: 0.5, speciesOk: false }];
      await firstValueFrom(this.api.saveSceneClips(videoId, sceneId, added));
      this.toast.show('Đã thêm clip cho cảnh');
      await this.router.navigate(['/video', videoId, 'dung']);
    } catch {
      this.toast.show('Chưa thêm được, bạn thử lại nhé');
    }
  }

  protected onFileInput(input: HTMLInputElement) {
    this.addFiles(input.files);
    input.value = '';
  }

  protected onDrop(event: DragEvent) {
    event.preventDefault();
    this.dragOver.set(false);
    this.addFiles(event.dataTransfer?.files ?? null);
  }

  private addFiles(files: FileList | null) {
    if (!files) return;
    for (const file of Array.from(files)) {
      const prefix = file.type.split('/')[0];
      const kind = KIND_BY_MIME[prefix];
      if (!kind) {
        this.toast.show(`"${file.name}" không phải ảnh, video hay âm thanh`);
        continue;
      }
      this.library.upload(file, kind);
    }
  }

  protected setField(media: Media, field: keyof MediaPatch, value: string) {
    void this.library.patch(media.id, { [field]: value });
  }

  protected async remove(media: Media) {
    await this.library.remove(media.id);
  }

  protected durationText(ms: number | null) {
    if (ms === null) return '';
    const seconds = Math.round(ms / 1000);
    return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  }

  private readonly match = computed(() => {
    const q = fold(this.query().trim());
    if (!q) return undefined;
    const ideas = this.store.ideas().filter((x) => x.keywords.length);
    return (
      ideas.find((x) => fold(x.animal) === q) ??
      (q.length > 2 ? ideas.find((x) => fold(x.animal).includes(q)) : undefined)
    );
  });
  protected readonly keywords = computed(() => {
    const q = this.query().trim();
    const base = this.match()?.keywords ?? (q ? [q] : []);
    // Đến từ màn Dựng để chọn clip cho một cảnh: thêm tên tiếng Anh của loài video đang nói tới, nếu có.
    const videoId = this.forVideo();
    const englishName = videoId ? this.species.byId(this.store.video(videoId)?.speciesId ?? null)?.englishName : undefined;
    return englishName && !base.includes(englishName) ? [...base, englishName] : base;
  });
  /** Gõ tiếng Việt mà kho ý tưởng không có con đó. */
  protected readonly needsEnglish = computed(
    () => !this.match() && /[^\x00-\x7f]/.test(this.query()),
  );
}

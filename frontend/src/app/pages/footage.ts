import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { LICENSES } from '../core/catalog';
import { MediaLibrary } from '../core/media';
import { Media, MediaKind, MediaPatch } from '../core/models';
import { fold } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { FootageLinks } from '../shared/footage-links';

const KIND_BY_MIME: Record<string, MediaKind> = { video: 'video', image: 'image', audio: 'audio' };

/** Điều khoản đọc ngày 24/12/2026. */
const LIBRARIES = [
  {
    name: 'Pexels',
    url: 'https://www.pexels.com/license/',
    allowed: 'Ảnh và video miễn phí, sửa được, không bắt buộc ghi công.',
    limits: 'Không bán lại bản gốc, không đưa lên kho ảnh khác.',
  },
  {
    name: 'Pixabay',
    url: 'https://pixabay.com/service/license-summary/',
    allowed: 'Miễn phí, sửa được, không bắt buộc ghi công.',
    limits:
      'Không phát lại nguyên cảnh, không dùng gây hiểu lầm. Cảnh có nhãn AI nằm lẫn trong kết quả.',
  },
  {
    name: 'Mixkit',
    url: 'https://mixkit.co/license/modal/videoFree/',
    allowed: 'Ghi rõ cho dùng trên YouTube và mạng xã hội, không bắt buộc ghi công.',
    limits: 'Kiểm tra giấy phép ở trang của từng cảnh.',
  },
  {
    name: 'Coverr',
    url: 'https://coverr.co/license',
    allowed: 'Miễn phí cả khi kiếm tiền, không bắt buộc ghi công.',
    limits: 'Có cảnh gắn nhãn AI. Không đăng ký Content ID cho cảnh này.',
  },
  {
    name: 'Công viên Yosemite (NPS)',
    url: 'https://www.nps.gov/yose/learn/photosmultimedia/b-roll.htm',
    allowed: 'Cảnh trên trang này thuộc phạm vi công cộng, dùng cho mọi mục đích.',
    limits: 'Chỉ có thiên nhiên và thú Bắc Mỹ. Trang khác của NPS thì đọc lại điều khoản.',
  },
  {
    name: 'NOAA Ocean Exploration',
    url: 'https://oceanexplorer.noaa.gov/backmatter/faqs.html',
    allowed: 'Phần lớn thuộc phạm vi công cộng, hợp với biển sâu.',
    limits: 'Ghi công theo dòng đi kèm. Vài ảnh có bản quyền riêng.',
  },
  {
    name: 'Cục Cá và Động vật hoang dã Mỹ',
    url: 'https://www.fws.gov/library/collections/b-roll-videos',
    allowed: 'Mời tải về dùng, xin ghi công USFWS.',
    limits: 'Vài video có nhạc bản quyền, nên bỏ tiếng gốc.',
  },
  {
    name: 'Wikimedia Commons',
    url: 'https://creativecommons.org/licenses/by-sa/4.0/',
    allowed: 'Có nhiều loài hiếm mà kho khác không có.',
    limits:
      'Mỗi tệp một giấy phép. CC BY và CC BY-SA phải ghi tác giả, link, giấy phép và nói rõ bạn đã sửa. CC BY-SA còn buộc bản dựng dùng lại giấy phép đó.',
  },
];

@Component({
  selector: 'app-footage',
  imports: [FootageLinks, RouterLink],
  templateUrl: './footage.html',
})
export class Footage implements OnInit {
  protected readonly store = inject(Store);
  protected readonly library = inject(MediaLibrary);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly licenses = LICENSES;
  protected readonly libraries = LIBRARIES;
  protected readonly query = signal('');
  protected readonly tab = signal<'minh' | 'mang'>('minh');
  protected readonly dragOver = signal(false);

  private readonly queryParams = toSignal(this.route.queryParamMap);
  /** Có khi mở từ màn Dựng để chọn clip cho một cảnh. */
  protected readonly forVideo = computed(() => this.queryParams()?.get('forVideo'));
  protected readonly forScene = computed(() => this.queryParams()?.get('forScene'));
  protected readonly pickingClip = computed(() => !!this.forVideo() && !!this.forScene());

  ngOnInit() {
    void this.library.load();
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
    return this.match()?.keywords ?? (q ? [q] : []);
  });
  /** Gõ tiếng Việt mà kho ý tưởng không có con đó. */
  protected readonly needsEnglish = computed(
    () => !this.match() && /[^\x00-\x7f]/.test(this.query()),
  );
}

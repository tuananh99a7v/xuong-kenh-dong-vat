import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { LICENSES } from '../core/catalog';
import { Jobs } from '../core/jobs';
import { MediaLibrary } from '../core/media';
import { Clip, Edit, EditSettings, Render, RenderProfile } from '../core/models';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { VoiceTakes } from '../core/voice-takes';

@Component({
  selector: 'app-edit',
  imports: [RouterLink, DatePipe],
  templateUrl: './edit.html',
})
export class EditPage {
  protected readonly api = inject(Api);
  protected readonly store = inject(Store);
  protected readonly library = inject(MediaLibrary);
  protected readonly voiceTakes = inject(VoiceTakes);
  protected readonly jobs = inject(Jobs);
  private readonly toast = inject(Toast);

  readonly id = input.required<string>();
  protected readonly video = computed(() => this.store.video(this.id()));
  protected readonly edit = signal<Edit | null>(null);
  protected readonly selectedScene = signal<string | null>(null);
  protected readonly licenses = LICENSES;
  protected readonly renders = signal<Render[]>([]);
  protected readonly exporting = signal<RenderProfile | null>(null);

  protected readonly musicOptions = computed(() => this.library.items().filter((x) => x.kind === 'audio' && x.status === 'ready'));
  protected readonly selectedSceneIndex = computed(() => {
    const scenes = this.video()?.scenes ?? [];
    return scenes.findIndex((x) => x.id === this.selectedScene());
  });

  /** Việc RenderVideo đang chạy cho video này, nếu có, để hiện "Đang dựng cảnh N trên M". */
  protected readonly renderJob = computed(() => {
    const jobIds = new Set(this.renders().map((x) => x.jobId).filter((x) => x !== null));
    return this.jobs.forVideo(this.id())().find((j) => j.type === 'RenderVideo' && jobIds.has(j.id) && (j.status === 'queued' || j.status === 'running'));
  });

  constructor() {
    effect(() => {
      void this.load(this.id());
      void this.library.load();
      void this.voiceTakes.load(this.id());
      void this.loadRenders(this.id());
    });
    // Việc dựng vừa xong (hoặc lỗi): nạp lại danh sách bản dựng để thấy tệp mới hoặc hết dòng tiến độ.
    effect(() => {
      const job = this.renderJob();
      if (job === undefined) void this.loadRenders(this.id());
    });
  }

  private async load(videoId: string) {
    try {
      const edit = await firstValueFrom(this.api.edit(videoId));
      this.edit.set(edit);
      if (!this.selectedScene() && edit.scenes.length) this.selectedScene.set(edit.scenes[0].sceneId);
    } catch {
      this.toast.show('Không mở được màn Dựng, bạn thử lại nhé');
    }
  }

  private async loadRenders(videoId: string) {
    try {
      this.renders.set(await firstValueFrom(this.api.renders(videoId)));
    } catch {
      // Màn Dựng vẫn dùng được không có danh sách bản đã xuất, không cần báo lỗi ồn ào.
    }
  }

  protected async exportRender(profile: RenderProfile) {
    this.exporting.set(profile);
    try {
      const render = await firstValueFrom(this.api.createRender(this.id(), profile));
      this.renders.update((list) => (list.some((x) => x.id === render.id) ? list : [render, ...list]));
      if (render.jobId) void this.jobs.loadRecent();
    } catch (e) {
      const detail = e instanceof HttpErrorResponse ? (e.error?.detail as string | undefined) : undefined;
      this.toast.show(detail ?? 'Chưa xuất được, bạn thử lại nhé');
    } finally {
      this.exporting.set(null);
    }
  }

  protected scene(sceneId: string) {
    return this.edit()?.scenes.find((x) => x.sceneId === sceneId);
  }

  protected sceneNarration(sceneId: string) {
    return this.video()?.scenes.find((x) => x.id === sceneId)?.narration ?? '';
  }

  protected sceneOnScreenText(sceneId: string) {
    return this.video()?.scenes.find((x) => x.id === sceneId)?.onScreenText ?? '';
  }

  protected sceneKeyword(sceneId: string) {
    return this.video()?.scenes.find((x) => x.id === sceneId)?.keyword ?? '';
  }

  protected media(assetId: string) {
    return this.library.items().find((x) => x.id === assetId);
  }

  protected select(sceneId: string) {
    this.selectedScene.set(sceneId);
  }

  protected secondsOf(ms: number) {
    return Math.round(ms / 1000);
  }

  /* ---------- clip ---------- */

  protected async saveClips(sceneId: string, clips: Clip[]) {
    try {
      const edit = await firstValueFrom(this.api.saveSceneClips(this.id(), sceneId, clips));
      this.edit.set(edit);
    } catch {
      this.toast.show('Chưa lưu được clip, bạn thử lại nhé');
    }
  }

  protected moveClip(sceneId: string, index: number, step: 1 | -1) {
    const clips = [...(this.scene(sceneId)?.clips ?? [])];
    clips.splice(index + step, 0, clips.splice(index, 1)[0]);
    void this.saveClips(sceneId, clips);
  }

  protected removeClip(sceneId: string, index: number) {
    const clips = (this.scene(sceneId)?.clips ?? []).filter((_, i) => i !== index);
    void this.saveClips(sceneId, clips);
  }

  protected setClip(sceneId: string, index: number, patch: Partial<Clip>) {
    const clips = (this.scene(sceneId)?.clips ?? []).map((c, i) => (i === index ? { ...c, ...patch } : c));
    void this.saveClips(sceneId, clips);
  }

  /* ---------- thiết lập ---------- */

  protected setSettings(patch: Partial<EditSettings>) {
    const current = this.edit()?.settings;
    if (!current) return;
    void this.saveSettings({ ...current, ...patch });
  }

  private async saveSettings(settings: EditSettings) {
    try {
      const edit = await firstValueFrom(this.api.saveEditSettings(this.id(), settings));
      this.edit.set(edit);
    } catch {
      this.toast.show('Chưa lưu được thiết lập, bạn thử lại nhé');
    }
  }
}

import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { STAGES, stageIndex } from './catalog';
import { Video, VideoStage } from './models';
import { Store } from './store';
import { Toast } from './toast';

/** Thao tác trên video dùng ở nhiều màn hình. */
@Injectable({ providedIn: 'root' })
export class VideoActions {
  private readonly store = inject(Store);
  private readonly toast = inject(Toast);
  private readonly router = inject(Router);

  setStage(video: Video, stage: VideoStage) {
    const old = video.stage;
    if (stage === old) return;
    this.store.edit(video.id, { stage }, 0);
    const text =
      stage === 'posted'
        ? 'Đã đăng! Vài ngày nữa ghi số liệu nhé'
        : `Chuyển sang: ${STAGES[stageIndex(stage)].name}`;
    this.toast.show(text, 'Hoàn tác', () => this.store.edit(video.id, { stage: old }, 0));
  }

  open = (id: string) => this.router.navigate(['/video', id]);

  async createAndOpen(ideaId?: string, seriesId?: string) {
    const video = await this.store.createVideo(ideaId, seriesId);
    if (video) await this.open(video.id);
  }

  async remove(video: Video) {
    if (!(await this.store.deleteVideo(video.id))) return;
    await this.router.navigate(['/ke-hoach']);
    this.toast.show('Đã xóa video', 'Hoàn tác', async () => {
      await this.store.restoreVideo(video.id);
      await this.open(video.id);
    });
  }
}

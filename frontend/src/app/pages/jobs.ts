import { Component, inject, OnInit } from '@angular/core';
import { Jobs } from '../core/jobs';
import { Job, JobStatus } from '../core/models';

const STATUS_NAMES: Record<JobStatus, string> = {
  queued: 'Đang chờ',
  running: 'Đang chạy',
  done: 'Xong',
  failed: 'Lỗi',
  canceled: 'Đã hủy',
};

const TYPE_NAMES: Record<string, string> = {
  Echo: 'Việc mẫu',
  Cleanup: 'Dọn dẹp',
};

@Component({
  selector: 'app-jobs',
  templateUrl: './jobs.html',
})
export class JobsPage implements OnInit {
  protected readonly jobs = inject(Jobs);
  protected readonly statusName = (s: JobStatus) => STATUS_NAMES[s];
  protected readonly typeName = (t: string) => TYPE_NAMES[t] ?? t;

  ngOnInit() {
    void this.jobs.loadRecent();
  }

  protected cancel(job: Job) {
    void this.jobs.cancel(job.id);
  }

  protected retry(job: Job) {
    void this.jobs.retry(job.id);
  }
}

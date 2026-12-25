import { provideHttpClient, HttpEventType } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { Video } from '../core/models';
import { PublishPage } from './publish';

type TestablePublish = {
  downloadForShare(): Promise<void>;
  shareToTikTok(): Promise<void>;
  shareStep: { (): string };
  downloadPercent: { (): number };
};

const VIDEO = {
  id: 'v1',
  title: 'Bạch tuộc có ba trái tim',
  caption: 'Mô tả',
  tags: '',
  doneChecks: [],
  posts: [],
  credits: [],
  clipCredits: [],
} as unknown as Video;

function defineShare(canShare: boolean, share?: (data: ShareData) => Promise<void>) {
  Object.defineProperty(navigator, 'canShare', {
    value: canShare ? () => true : undefined,
    configurable: true,
  });
  Object.defineProperty(navigator, 'share', {
    value: share,
    configurable: true,
  });
}

describe('PublishPage, gửi sang TikTok', () => {
  let fixture: ComponentFixture<PublishPage>;
  let component: TestablePublish;
  let http: HttpTestingController;
  let toast: Toast;

  beforeEach(() => {
    URL.createObjectURL = vi.fn(() => 'blob:fake');
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    TestBed.inject(Store).put(VIDEO);
    toast = TestBed.inject(Toast);

    fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', 'v1');
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/videos/v1/renders').flush([
      { id: 'r1', profile: 'final', jobId: null, assetId: 'a1', isOutdated: false, createdAt: new Date().toISOString() },
    ]);
    component = fixture.componentInstance as unknown as TestablePublish;
  });

  afterEach(() => http.verify());

  async function download() {
    const promise = component.downloadForShare();
    const req = http.expectOne('/api/media/a1/content');
    req.event({ type: HttpEventType.DownloadProgress, loaded: 50, total: 100 } as never);
    req.flush(new Blob(['x'], { type: 'video/mp4' }));
    await promise;
  }

  it('bấm lần một tải tệp, chưa chia sẻ gì', async () => {
    await download();
    expect(component.shareStep()).toBe('ready');
    expect(component.downloadPercent()).toBe(50);
  });

  it('máy không có canShare thì không gọi share, báo người dùng tải về', async () => {
    defineShare(false);
    await download();
    await component.shareToTikTok();
    expect(component.shareStep()).toBe('ready');
    expect(toast.current()?.text).toContain('không mở được bảng chia sẻ');
  });

  it('bấm lần hai mới gọi navigator.share, đúng với tệp vừa tải', async () => {
    const share = vi.fn().mockResolvedValue(undefined);
    defineShare(true, share);
    await download();
    await component.shareToTikTok();
    expect(share).toHaveBeenCalledTimes(1);
    const file = share.mock.calls[0][0].files[0] as File;
    expect(file.name).toBe('v1.mp4');
    expect(component.shareStep()).toBe('ready');
  });

  it('người dùng đóng bảng chia sẻ (AbortError) không hiện lỗi', async () => {
    const abort = new DOMException('đóng bảng', 'AbortError');
    defineShare(true, vi.fn().mockRejectedValue(abort));
    await download();
    await component.shareToTikTok();
    expect(toast.current()?.text ?? '').not.toMatch(/chưa chia sẻ được/i);
    expect(component.shareStep()).toBe('ready');
  });
});

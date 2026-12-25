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
  channelId: 'c1',
  title: 'Bạch tuộc có ba trái tim',
  caption: 'Mô tả',
  tags: '',
  publishDate: '2026-12-29',
  doneChecks: [],
  posts: [],
  credits: [],
  clipCredits: [],
} as unknown as Video;

/** Jobs mở EventSource ngay khi được inject; jsdom không có lớp này, phải giả một cái tối thiểu. */
class FakeEventSource {
  close() {}
  addEventListener() {}
}
(globalThis as unknown as { EventSource: unknown }).EventSource = FakeEventSource;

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
    http.expectOne('/api/accounts?channelId=c1').flush([]);
    http.expectOne('/api/videos/v1/publications').flush([]);
    http.expectOne('/api/videos/v1/edit').flush({ settings: {}, scenes: [], totalMs: 0, canRender: false });
    http.expectOne('/api/videos/v1/claims').flush([]);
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

type TestableYouTube = {
  youTubeAccount: { (): unknown };
  activeYouTube: { (): { id: string; status: string } | undefined };
  failedYouTube: { (): { id: string; error: string } | undefined };
  title: { (): string; set(v: string): void };
  mode: { (): string; set(v: string): void };
  tagsText: { (): string; set(v: string): void };
  publishAt: { (): string; set(v: string): void };
  confirming: { (): boolean };
  openConfirm(): void;
  confirmPublish(): Promise<void>;
  cancelYouTube(): Promise<void>;
  retryYouTube(): Promise<void>;
};

const ACCOUNT = { id: 'acc1', channelId: 'c1', platform: 'youTube', externalId: 'UC1', displayName: 'Kênh', status: 'active' };

describe('PublishPage, đăng YouTube', () => {
  let fixture: ComponentFixture<PublishPage>;
  let component: TestableYouTube;
  let http: HttpTestingController;

  async function setup(accounts: unknown[], publications: unknown[]) {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    TestBed.inject(Store).put(VIDEO);
    fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', 'v1');
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/videos/v1/renders').flush([
      { id: 'r1', profile: 'final', jobId: null, assetId: 'a1', isOutdated: false, createdAt: new Date().toISOString() },
    ]);
    http.expectOne('/api/accounts?channelId=c1').flush(accounts);
    http.expectOne('/api/videos/v1/publications').flush(publications);
    http.expectOne('/api/videos/v1/edit').flush({ settings: {}, scenes: [], totalMs: 0, canRender: false });
    http.expectOne('/api/videos/v1/claims').flush([]);
    // loadYouTubeState tự chạy qua effect, không có handle để await trực tiếp; nhường việc một nhịp
    // macrotask để toàn bộ chuỗi microtask của Promise.all bên trong nó chạy xong trước khi đọc kết quả.
    await new Promise((r) => setTimeout(r, 0));
    component = fixture.componentInstance as unknown as TestableYouTube;
  }

  afterEach(() => http.verify());

  it('chưa nối tài khoản thì không cho đăng', async () => {
    await setup([], []);
    expect(component.youTubeAccount()).toBeUndefined();
    expect(fixture.nativeElement.textContent).toContain('Chưa nối tài khoản YouTube');
  });

  it('bấm hẹn đăng mở hộp xác nhận rồi mới gửi đúng nội dung', async () => {
    await setup([ACCOUNT], []);
    component.mode.set('now');
    component.title.set('Tiêu đề mới');
    component.tagsText.set('dong-vat, bach-tuoc');
    component.openConfirm();
    expect(component.confirming()).toBe(true);

    const promise = component.confirmPublish();
    const req = http.expectOne('/api/videos/v1/publications');
    expect(req.request.body).toMatchObject({
      platform: 'youTube', mode: 'now', renderId: 'r1', title: 'Tiêu đề mới',
      tags: ['dong-vat', 'bach-tuoc'], publishAt: null,
    });
    req.flush({ id: 'p1', platform: 'youTube', mode: 'now', status: 'queued', title: 'Tiêu đề mới', publishAt: null, externalUrl: '', error: '', jobId: null, updatedAt: new Date().toISOString() });
    await promise;
    expect(component.confirming()).toBe(false);
  });

  it('lần đăng đang chạy thì hiện nút hủy, gọi đúng đường hủy', async () => {
    await setup([ACCOUNT], [{ id: 'p1', platform: 'youTube', mode: 'now', status: 'uploading', title: 'x', publishAt: null, externalUrl: '', error: '', jobId: null, updatedAt: new Date().toISOString() }]);
    expect(component.activeYouTube()?.id).toBe('p1');

    const promise = component.cancelYouTube();
    const req = http.expectOne('/api/publications/p1/cancel');
    req.flush({ id: 'p1', platform: 'youTube', mode: 'now', status: 'canceled', title: 'x', publishAt: null, externalUrl: '', error: '', jobId: null, updatedAt: new Date().toISOString() });
    await promise;
  });

  it('lần đăng lỗi thì hiện nút đăng lại, gọi đúng đường đăng lại', async () => {
    await setup([ACCOUNT], [{ id: 'p1', platform: 'youTube', mode: 'now', status: 'failed', title: 'x', publishAt: null, externalUrl: '', error: 'Mất mạng', jobId: null, updatedAt: new Date().toISOString() }]);
    expect(component.failedYouTube()?.error).toBe('Mất mạng');

    const promise = component.retryYouTube();
    const req = http.expectOne('/api/publications/p1/retry');
    req.flush({ id: 'p1', platform: 'youTube', mode: 'now', status: 'queued', title: 'x', publishAt: null, externalUrl: '', error: '', jobId: null, updatedAt: new Date().toISOString() });
    await promise;
  });
});

type TestableLoaiCheck = { loaiChecked: { (): boolean }; toggleCheck(check: string, on: boolean): void };
const VIDEO_WITH_SPECIES = { ...VIDEO, speciesId: 'sp1', doneChecks: [] } as unknown as Video;

describe('PublishPage, mục kiểm tra loai tự tính theo clip đã xác nhận', () => {
  async function setupWithClips(clips: { speciesOk: boolean }[]) {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    TestBed.inject(Store).put(VIDEO_WITH_SPECIES);
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', 'v1');
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/videos/v1/renders').flush([]);
    http.expectOne('/api/accounts?channelId=c1').flush([]);
    http.expectOne('/api/videos/v1/publications').flush([]);
    http.expectOne('/api/videos/v1/edit').flush({ settings: {}, scenes: [{ sceneId: 's1', voiceMs: 0, frames: 0, clips, problems: [] }], totalMs: 0, canRender: false });
    http.expectOne('/api/videos/v1/claims').flush([]);
    await new Promise((r) => setTimeout(r, 0));
    return { component: fixture.componentInstance as unknown as TestableLoaiCheck, http };
  }

  it('còn clip chưa xác nhận thì chưa đạt, không tích tay được', async () => {
    const { component, http } = await setupWithClips([{ speciesOk: true }, { speciesOk: false }]);
    expect(component.loaiChecked()).toBe(false);
    component.toggleCheck('loai', true);
    http.verify(); // không có yêu cầu nào khác đang chờ: store.edit (PUT) không được gọi vì bị chặn ngay trong toggleCheck
  });

  it('mọi clip đã xác nhận đúng loài thì tự đạt', async () => {
    const { component, http } = await setupWithClips([{ speciesOk: true }, { speciesOk: true }]);
    expect(component.loaiChecked()).toBe(true);
    http.verify();
  });

  it('chưa có clip nào thì chưa đạt', async () => {
    const { component, http } = await setupWithClips([]);
    expect(component.loaiChecked()).toBe(false);
    http.verify();
  });
});

type TestableSaiCheck = { saiChecked: { (): boolean }; toggleCheck(check: string, on: boolean): void };

describe('PublishPage, mục kiểm tra sai tự tính theo kiểm chứng', () => {
  async function setupWithClaims(claims: unknown[]) {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    TestBed.inject(Store).put(VIDEO);
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', 'v1');
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/videos/v1/renders').flush([]);
    http.expectOne('/api/accounts?channelId=c1').flush([]);
    http.expectOne('/api/videos/v1/publications').flush([]);
    http.expectOne('/api/videos/v1/edit').flush({ settings: {}, scenes: [], totalMs: 0, canRender: false });
    http.expectOne('/api/videos/v1/claims').flush(claims);
    await new Promise((r) => setTimeout(r, 0));
    return { component: fixture.componentInstance as unknown as TestableSaiCheck, http };
  }

  const okClaim = { id: 'c1', sceneId: 's1', text: 't', sourceUrl: 'https://a', quote: 'q', quoteFound: true, verdict: 'supported', note: '', isAccepted: false, isStale: false };

  it('chưa kiểm chứng lần nào thì tích tay như cũ', async () => {
    const { component, http } = await setupWithClaims([]);
    expect(component.saiChecked()).toBe(false);
    http.verify();
  });

  it('còn dòng chưa có bằng chứng và chưa chấp nhận thì chưa đạt, không tích tay được', async () => {
    const { component, http } = await setupWithClaims([{ ...okClaim, quoteFound: false, verdict: 'missing' }]);
    expect(component.saiChecked()).toBe(false);
    component.toggleCheck('sai', true);
    http.verify();
  });

  it('dòng Supported với quoteFound true thì tự đạt', async () => {
    const { component, http } = await setupWithClaims([okClaim]);
    expect(component.saiChecked()).toBe(true);
    http.verify();
  });

  it('dòng đã chấp nhận dù không Supported vẫn tính là đạt', async () => {
    const { component, http } = await setupWithClaims([{ ...okClaim, quoteFound: false, verdict: 'missing', isAccepted: true }]);
    expect(component.saiChecked()).toBe(true);
    http.verify();
  });

  it('dòng đã cũ (lời đọc đổi) thì chưa đạt dù trước đó Supported', async () => {
    const { component, http } = await setupWithClaims([{ ...okClaim, isStale: true }]);
    expect(component.saiChecked()).toBe(false);
    http.verify();
  });
});

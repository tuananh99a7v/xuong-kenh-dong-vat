import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Video } from './models';
import { Store } from './store';
import { Toast } from './toast';

const VIDEO = {
  id: 'v1',
  version: 1,
  title: 'Cũ',
  stage: 'writing',
  publishDate: null,
  scenes: [],
  posts: [],
  createdAt: '2026-12-24T00:00:00Z',
} as unknown as Video;

describe('Store', () => {
  let store: Store;
  let http: HttpTestingController;
  const tick = (ms: number) => vi.advanceTimersByTimeAsync(ms);

  async function open(video = VIDEO) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(Store);
    http = TestBed.inject(HttpTestingController);
    void store.load();
    http.expectOne('/api/ideas').flush([]);
    http.expectOne('/api/scripts').flush([]);
    http.expectOne('/api/scripts/ids').flush([]);
    http
      .expectOne('/api/channels')
      .flush([{ id: 'c1', name: '', angle: '', postDays: [], pace: 3.5, postTime: '19:00:00' }]);
    await tick(0);
    http.expectOne((r) => r.url === '/api/videos').flush([video]);
    http.expectOne((r) => r.url === '/api/series').flush([]);
    await tick(0);
  }

  beforeEach(() => {
    vi.useFakeTimers();
    localStorage.clear();
  });
  afterEach(() => vi.useRealTimers());

  it('gom nhiều lần gõ thành một lần lưu, gõ tiếp khi đang lưu thì không mất chữ', async () => {
    await open();
    store.edit('v1', { title: 'M' });
    store.edit('v1', { title: 'Mới' });
    expect(store.saveState()).toBe('saving');
    await tick(700);
    const first = http.expectOne('/api/videos/v1');
    expect(first.request.body.title).toBe('Mới');

    store.edit('v1', { title: 'Mới hơn' });
    await tick(700);
    http.expectNone('/api/videos/v1');
    first.flush({ ...VIDEO, version: 2, title: 'Mới' });
    await tick(0);
    const second = http.expectOne('/api/videos/v1');
    expect(second.request.body).toMatchObject({ title: 'Mới hơn', version: 2 });
    second.flush({ ...VIDEO, version: 3 });
    await tick(0);
    expect(store.video('v1')).toMatchObject({ title: 'Mới hơn', version: 3 });
    expect(store.saveState()).toBe('saved');
  });

  it('máy khác sửa trước thì hiện bản đó, vẫn lấy lại được bản của mình', async () => {
    await open();
    store.edit('v1', { title: 'Của tôi' }, 0);
    await tick(0);
    http
      .expectOne('/api/videos/v1')
      .flush({ ...VIDEO, version: 9, title: 'Máy khác' }, { status: 409, statusText: 'Conflict' });
    await tick(0);
    expect(store.video('v1')?.title).toBe('Máy khác');

    TestBed.inject(Toast).press();
    await tick(0);
    expect(http.expectOne('/api/videos/v1').request.body).toMatchObject({
      title: 'Của tôi',
      version: 9,
    });
  });

  it('mất mạng thì giữ bản nháp trong trình duyệt rồi tự lưu lại', async () => {
    await open();
    store.edit('v1', { title: 'Gõ lúc mất mạng' }, 0);
    await tick(0);
    http.expectOne('/api/videos/v1').error(new ProgressEvent('error'));
    await tick(0);
    expect(store.saveState()).toBe('failed');
    expect(localStorage.length).toBe(1);

    await tick(10_000);
    http.expectOne('/api/videos/v1').flush({ ...VIDEO, version: 2 });
    await tick(0);
    expect(store.saveState()).toBe('saved');
    expect(localStorage.length).toBe(0);
  });

  it('mở lại trang thì lưu tiếp bản nháp còn sót', async () => {
    localStorage.setItem('xuong-kenh-ban-nhap', JSON.stringify([{ ...VIDEO, title: 'Nháp' }]));
    await open();
    await tick(0);
    expect(http.expectOne('/api/videos/v1').request.body.title).toBe('Nháp');
  });

  it('đổi kênh lúc đang gõ thì lưu xong bản đang gõ trước, rồi tải lại kế hoạch của kênh mới', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(Store);
    http = TestBed.inject(HttpTestingController);
    void store.load();
    http.expectOne('/api/ideas').flush([]);
    http.expectOne('/api/scripts').flush([]);
    http.expectOne('/api/scripts/ids').flush([]);
    http.expectOne('/api/channels').flush([
      { id: 'c1', name: 'Kênh 1', angle: '', postDays: [], pace: 3.5, postTime: '19:00:00' },
      { id: 'c2', name: 'Kênh 2', angle: '', postDays: [], pace: 3.5, postTime: '19:00:00' },
    ]);
    await tick(0);
    http.expectOne((r) => r.url === '/api/videos').flush([VIDEO]);
    http.expectOne((r) => r.url === '/api/series').flush([]);
    await tick(0);

    store.edit('v1', { title: 'Đang gõ dở' });
    const switching = store.switchChannel('c2');
    await tick(0);
    const put = http.expectOne('/api/videos/v1');
    expect(put.request.body.title).toBe('Đang gõ dở');
    put.flush({ ...VIDEO, version: 2, title: 'Đang gõ dở' });
    await tick(0);

    http.expectOne((r) => r.url === '/api/videos').flush([]);
    http.expectOne((r) => r.url === '/api/series').flush([]);
    await tick(0);
    http.expectOne('/api/scripts').flush([]);
    await switching;

    expect(store.channel().id).toBe('c2');
    expect(store.video('v1')).toBeUndefined();
    expect(localStorage.getItem('xuong-kenh-kenh-da-chon')).toBe('c2');
  });
});

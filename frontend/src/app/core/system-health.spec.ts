import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Auth } from './auth';
import { AuthState, SystemStatus } from './models';
import { SystemHealth } from './system-health';

type TestableHealth = { tick(): Promise<void> };

const GB = 1024 * 1024 * 1024;

function status(patch: Partial<SystemStatus>): SystemStatus {
  return { freeBytes: 20 * GB, byKind: [], lastBackup: { at: new Date().toISOString(), bytes: 1000 }, stuckJobs: 0, ...patch };
}

describe('SystemHealth', () => {
  let http: HttpTestingController;
  let auth: Auth;
  let health: SystemHealth;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(Auth);
    health = TestBed.inject(SystemHealth);
    // Mọi lần tạo SystemHealth đều tự gọi tick() một lần (effect ban đầu); dọn sạch request đó trước
    // khi mỗi test tự gọi tick() theo ý mình, để không lẫn với request đang mong đợi.
    for (const req of http.match('/api/system/status')) req.flush(status({}));
  });

  function asOwner() {
    auth.state.set({ needsSetup: false, user: { id: 'u1', username: 'chu-kenh', displayName: 'Chủ', role: 'owner', isDisabled: false } } as AuthState);
  }

  afterEach(() => http.verify());

  it('không phải chủ kênh thì không gọi, không cảnh báo', async () => {
    await (health as unknown as TestableHealth).tick();
    http.expectNone('/api/system/status');
    expect(health.warning()).toBeNull();
  });

  it('chủ kênh: ổ gần đầy thì cảnh báo trước hết', async () => {
    asOwner();
    const tick = (health as unknown as TestableHealth).tick();
    http.expectOne('/api/system/status').flush(status({ freeBytes: 2 * GB }));
    await tick;
    expect(health.warning()).toMatch(/Ổ đĩa gần đầy/);
  });

  it('việc kẹt quá 2 phút thì cảnh báo', async () => {
    asOwner();
    const tick = (health as unknown as TestableHealth).tick();
    http.expectOne('/api/system/status').flush(status({ stuckJobs: 2 }));
    await tick;
    expect(health.warning()).toMatch(/chờ quá 2 phút/);
  });

  it('chưa có bản sao lưu nào thì cảnh báo', async () => {
    asOwner();
    const tick = (health as unknown as TestableHealth).tick();
    http.expectOne('/api/system/status').flush(status({ lastBackup: null }));
    await tick;
    expect(health.warning()).toMatch(/Chưa có bản sao lưu/);
  });

  it('bản sao lưu quá 48 giờ thì cảnh báo', async () => {
    asOwner();
    const old = new Date(Date.now() - 49 * 3_600_000).toISOString();
    const tick = (health as unknown as TestableHealth).tick();
    http.expectOne('/api/system/status').flush(status({ lastBackup: { at: old, bytes: 1 } }));
    await tick;
    expect(health.warning()).toMatch(/quá 48 giờ/);
  });

  it('mọi thứ ổn thì không cảnh báo', async () => {
    asOwner();
    const tick = (health as unknown as TestableHealth).tick();
    http.expectOne('/api/system/status').flush(status({}));
    await tick;
    expect(health.warning()).toBeNull();
  });
});

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Assistant } from './assistant';
import { Toast } from './toast';

describe('Assistant, hạn mức gần hết tự chuyển sang hộp chép dán', () => {
  let http: HttpTestingController;
  let assistant: Assistant;
  let toast: Toast;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    assistant = TestBed.inject(Assistant);
    toast = TestBed.inject(Toast);
    assistant.hasKey.set(true);
  });

  afterEach(() => http.verify());

  it('402 (hết hạn mức) thì báo đúng câu rồi mở hộp dán, không báo lỗi chung', async () => {
    const shown = vi.spyOn(toast, 'show');
    const promise = assistant.ask({ task: 'names' }, 'Đang nghĩ tên…');
    // ask() đợi store.flushAll() (ít nhất một nhịp microtask) trước khi gọi /api/ai/run.
    await new Promise((r) => setTimeout(r, 0));
    http.expectOne('/api/ai/run').flush({ title: 'Đã gần hết hạn mức tháng này, bạn dán giúp nhé' }, { status: 402, statusText: 'Payment Required' });

    // ask() giờ chuyển sang xin câu lệnh để dán, như khi chưa có khóa API.
    await new Promise((r) => setTimeout(r, 0));
    http.expectOne('/api/ai/prompt').flush({ prompt: 'câu lệnh', needsWeb: false });
    await new Promise((r) => setTimeout(r, 0)); // mở hộp dán (this.paste.set) chạy ở nhịp microtask sau đó

    expect(shown).toHaveBeenCalledWith('Đã gần hết hạn mức tháng này, bạn dán giúp nhé');
    expect(assistant.paste()).not.toBeNull();

    assistant.paste()?.finish(null); // đóng hộp, không dán gì — kết thúc gọn cho test
    expect(await promise).toBeNull();
  });

  it('lỗi khác 402 thì báo lỗi chung, không mở hộp dán', async () => {
    const shown = vi.spyOn(toast, 'show');
    const promise = assistant.ask({ task: 'names' }, 'Đang nghĩ tên…');
    await new Promise((r) => setTimeout(r, 0));
    http.expectOne('/api/ai/run').flush({ title: 'Claude chưa trả lời được, bạn thử lại nhé' }, { status: 502, statusText: 'Bad Gateway' });

    expect(await promise).toBeNull();
    expect(shown).toHaveBeenCalledWith('Claude chưa trả lời được, bạn thử lại nhé');
    expect(assistant.paste()).toBeNull();
  });
});

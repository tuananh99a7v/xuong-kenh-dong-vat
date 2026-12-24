import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Scene } from '../core/models';
import { Teleprompter } from './teleprompter';

class FakeRecorder {
  static isTypeSupported = () => true;
  ondataavailable: ((e: { data: Blob }) => void) | null = null;
  mimeType = 'audio/webm;codecs=opus';
  private listeners: Record<string, (() => void)[]> = {};

  start() {}

  stop() {
    this.ondataavailable?.({ data: new Blob(['x']) });
    (this.listeners['stop'] ?? []).forEach((cb) => cb());
  }

  addEventListener(type: string, cb: () => void) {
    (this.listeners[type] ??= []).push(cb);
  }
}

class FakeAudioContext {
  createMediaStreamSource() {
    return { connect: () => {} };
  }
  createAnalyser() {
    return { fftSize: 0, frequencyBinCount: 8, getByteFrequencyData: () => {} };
  }
  close() {
    return Promise.resolve();
  }
}

const SCENES: Scene[] = [
  { id: 's1', narration: 'Một', onScreenText: '', footage: '', keyword: '' },
  { id: 's2', narration: 'Hai', onScreenText: '', footage: '', keyword: '' },
  { id: 's3', narration: 'Ba', onScreenText: '', footage: '', keyword: '' },
];

describe('Teleprompter, chế độ thu giọng', () => {
  let fixture: ComponentFixture<Teleprompter>;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    (globalThis as unknown as { MediaRecorder: unknown }).MediaRecorder = FakeRecorder;
    (globalThis as unknown as { AudioContext: unknown }).AudioContext = FakeAudioContext;
    Object.defineProperty(navigator, 'mediaDevices', {
      value: { getUserMedia: vi.fn().mockResolvedValue({ getTracks: () => [] }) },
      configurable: true,
    });
    Object.defineProperty(window, 'isSecureContext', { value: true, configurable: true });
    // jsdom không đọc được byte của Blob giả; URL.createObjectURL thật không cần trong test này.
    URL.createObjectURL = vi.fn(() => 'blob:fake');
    URL.revokeObjectURL = vi.fn();

    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(Teleprompter);
    fixture.componentRef.setInput('scenes', SCENES);
    fixture.componentRef.setInput('mode', 'record');
    fixture.componentRef.setInput('videoId', 'v1');
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('đi hết 3 cảnh, đúng 3 lần gửi đúng mã cảnh', async () => {
    const instance = fixture.componentInstance as unknown as {
      stopRecording(): Promise<void>;
      nextScene(): Promise<void>;
      phase: { (): string };
    };
    fixture.detectChanges();

    for (const scene of SCENES) {
      await vi.advanceTimersByTimeAsync(3000);
      expect(instance.phase()).toBe('recording');

      await instance.stopRecording();
      expect(instance.phase()).toBe('review');

      const next = instance.nextScene();
      const req = http.expectOne(`/api/videos/v1/scenes/${scene.id}/voice`);
      expect(req.request.method).toBe('POST');
      req.flush({});
      await next;

      // upload() nhân tiện tự kiểm tra tiến độ xử lý (GET danh sách giọng); dọn nốt để không treo request.
      for (const pending of http.match('/api/videos/v1/voice')) pending.flush([]);
    }
  });
});

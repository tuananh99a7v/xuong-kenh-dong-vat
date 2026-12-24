import { Injectable, signal } from '@angular/core';

const PREFERRED_MIME = 'audio/webm;codecs=opus';
const FALLBACK_MIME = 'audio/mp4';

/** Thu âm bằng MediaRecorder, xin micro với echoCancellation và noiseSuppression. */
@Injectable({ providedIn: 'root' })
export class VoiceRecorder {
  readonly supported =
    typeof MediaRecorder !== 'undefined' && !!navigator.mediaDevices?.getUserMedia && window.isSecureContext;

  /** 0 đến 1, cập nhật khi đang thu. */
  readonly level = signal(0);

  private stream?: MediaStream;
  private recorder?: MediaRecorder;
  private chunks: Blob[] = [];
  private audioContext?: AudioContext;
  private meterFrame = 0;

  async start(): Promise<void> {
    this.stream = await navigator.mediaDevices.getUserMedia({
      audio: { echoCancellation: true, noiseSuppression: true },
    });
    const mimeType = MediaRecorder.isTypeSupported(PREFERRED_MIME) ? PREFERRED_MIME : FALLBACK_MIME;
    this.chunks = [];
    this.recorder = new MediaRecorder(this.stream, { mimeType });
    this.recorder.ondataavailable = (e) => {
      if (e.data.size > 0) this.chunks.push(e.data);
    };
    this.recorder.start();
    this.watchLevel(this.stream);
  }

  stop(): Promise<Blob> {
    return new Promise((resolve) => {
      const recorder = this.recorder;
      if (!recorder) return resolve(new Blob());
      recorder.addEventListener(
        'stop',
        () => {
          resolve(new Blob(this.chunks, { type: recorder.mimeType }));
          this.release();
        },
        { once: true },
      );
      recorder.stop();
    });
  }

  cancel() {
    this.recorder?.stop();
    this.release();
  }

  private release() {
    this.stream?.getTracks().forEach((t) => t.stop());
    this.stream = undefined;
    cancelAnimationFrame(this.meterFrame);
    void this.audioContext?.close();
    this.audioContext = undefined;
    this.level.set(0);
  }

  private watchLevel(stream: MediaStream) {
    this.audioContext = new AudioContext();
    const source = this.audioContext.createMediaStreamSource(stream);
    const analyser = this.audioContext.createAnalyser();
    analyser.fftSize = 512;
    source.connect(analyser);
    const data = new Uint8Array(analyser.frequencyBinCount);

    const tick = () => {
      analyser.getByteFrequencyData(data);
      this.level.set(data.reduce((sum, x) => sum + x, 0) / data.length / 255);
      this.meterFrame = requestAnimationFrame(tick);
    };
    tick();
  }
}

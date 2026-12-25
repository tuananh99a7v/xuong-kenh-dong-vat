import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { AuthState } from './models';

/// Ai đang đăng nhập, needsSetup là chưa có chủ kênh nào. null là chưa biết (đang hỏi máy chủ lần đầu).
@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly api = inject(Api);
  readonly state = signal<AuthState | null>(null);
  private loading: Promise<AuthState> | null = null;

  /** Gọi nhiều lần không sao, chỉ hỏi máy chủ một lần cùng lúc. */
  async load(): Promise<AuthState> {
    this.loading ??= firstValueFrom(this.api.authState())
      .then((state) => {
        this.state.set(state);
        return state;
      })
      .finally(() => {
        this.loading = null;
      });
    return this.loading;
  }

  async setup(code: string, username: string, displayName: string, password: string) {
    const user = await firstValueFrom(this.api.authSetup(code, username, displayName, password));
    this.state.set({ needsSetup: false, user });
  }

  async login(username: string, password: string) {
    const user = await firstValueFrom(this.api.login(username, password));
    this.state.set({ needsSetup: false, user });
  }

  async logout() {
    await firstValueFrom(this.api.logout());
    this.state.set({ needsSetup: false, user: null });
  }
}

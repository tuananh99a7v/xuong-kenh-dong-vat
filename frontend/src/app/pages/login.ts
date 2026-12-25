import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Auth } from '../core/auth';

@Component({
  selector: 'app-login',
  templateUrl: './login.html',
})
export class LoginPage implements OnInit {
  private readonly auth = inject(Auth);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly needsSetup = signal(false);
  protected readonly error = signal('');
  protected readonly working = signal(false);

  protected readonly code = signal('');
  protected readonly username = signal('');
  protected readonly displayName = signal('');
  protected readonly password = signal('');

  async ngOnInit() {
    const state = await this.auth.load();
    this.needsSetup.set(state.needsSetup);
    this.loading.set(false);
    if (!state.needsSetup && state.user) await this.goToReturnUrl();
  }

  protected async submit() {
    this.error.set('');
    this.working.set(true);
    try {
      if (this.needsSetup()) {
        await this.auth.setup(this.code().trim(), this.username().trim(), this.displayName().trim(), this.password());
      } else {
        await this.auth.login(this.username().trim(), this.password());
      }
      await this.goToReturnUrl();
    } catch (e) {
      this.error.set(
        this.needsSetup()
          ? 'Mã hoặc dữ liệu không đúng, bạn kiểm tra lại nhé'
          : 'Sai tên đăng nhập hoặc mật khẩu',
      );
      void e;
    } finally {
      this.working.set(false);
    }
  }

  private async goToReturnUrl() {
    const target = this.route.snapshot.queryParamMap.get('tiep') || '/ke-hoach';
    await this.router.navigateByUrl(target);
  }
}

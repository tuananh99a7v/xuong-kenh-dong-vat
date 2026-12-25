import { Routes } from '@angular/router';
import { authGuard } from './core/auth-guard';

const APP = 'Xưởng kênh động vật';

export const routes: Routes = [
  {
    path: 'dang-nhap',
    title: `Đăng nhập | ${APP}`,
    loadComponent: () => import('./pages/login').then((m) => m.LoginPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'ke-hoach' },
      {
        path: 'ke-hoach',
        title: `Kế hoạch | ${APP}`,
        loadComponent: () => import('./pages/plan').then((m) => m.Plan),
      },
      {
        path: 'y-tuong',
        title: `Ý tưởng | ${APP}`,
        loadComponent: () => import('./pages/ideas').then((m) => m.Ideas),
      },
      {
        path: 'kho-canh',
        title: `Kho cảnh | ${APP}`,
        loadComponent: () => import('./pages/footage').then((m) => m.Footage),
      },
      {
        path: 'ket-qua',
        title: `Kết quả | ${APP}`,
        loadComponent: () => import('./pages/results').then((m) => m.Results),
      },
      {
        path: 'video/:id',
        title: `Soạn video | ${APP}`,
        loadComponent: () => import('./pages/video-editor').then((m) => m.VideoEditor),
      },
      {
        path: 'video/:id/dung',
        title: `Dựng | ${APP}`,
        loadComponent: () => import('./pages/edit').then((m) => m.EditPage),
      },
      {
        path: 'video/:id/dang',
        title: `Đăng | ${APP}`,
        loadComponent: () => import('./pages/publish').then((m) => m.PublishPage),
      },
      {
        path: 'video/:id/so-lieu',
        title: `Số liệu | ${APP}`,
        loadComponent: () => import('./pages/metrics').then((m) => m.MetricsPage),
      },
      {
        path: 'viec',
        title: `Việc đang chạy | ${APP}`,
        loadComponent: () => import('./pages/jobs').then((m) => m.JobsPage),
      },
      {
        path: 'thiet-lap',
        title: `Thiết lập | ${APP}`,
        loadComponent: () => import('./pages/settings').then((m) => m.Settings),
      },
      { path: '**', redirectTo: 'ke-hoach' },
    ],
  },
];

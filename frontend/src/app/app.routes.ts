import { Routes } from '@angular/router';

const APP = 'Xưởng kênh động vật';

export const routes: Routes = [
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
    path: 'canh-quay',
    title: `Cảnh quay và luật | ${APP}`,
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
    path: 'viec',
    title: `Việc đang chạy | ${APP}`,
    loadComponent: () => import('./pages/jobs').then((m) => m.JobsPage),
  },
  { path: '**', redirectTo: 'ke-hoach' },
];

import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import {
  Account,
  AiPrompt,
  AiRequest,
  AiResult,
  AiUsage,
  Claim,
  Channel,
  Clip,
  Edit,
  EditSettings,
  FootageProviderStatus,
  FootageResult,
  Idea,
  Job,
  ManualMetricRequest,
  Media,
  MediaKind,
  MediaPatch,
  NewIdea,
  Platform,
  PlatformMetrics,
  Publication,
  PublishRequest,
  Render,
  ReportSummary,
  Series,
  SeriesRequest,
  Species,
  SpeciesRequest,
  RenderProfile,
  ScheduleResult,
  Script,
  SceneVoice,
  Stats,
  AuthState,
  SystemStatus,
  TtsUsage,
  TtsVoiceInfo,
  User,
  UserRole,
  Video,
  VoiceTake,
  WeeklyReport,
} from './models';

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  ideas = () => this.http.get<Idea[]>('/api/ideas');
  addIdea = (idea: NewIdea) => this.http.post<Idea>('/api/ideas', idea);
  checkIdea = (id: string) => this.http.post<Idea>(`/api/ideas/${id}/check`, null);
  deleteIdea = (id: string) => this.http.delete<void>(`/api/ideas/${id}`);
  restoreIdea = (id: string) => this.http.post<Idea>(`/api/ideas/${id}/restore`, null);

  scripts = () => this.http.get<Script[]>('/api/scripts');
  scriptIds = () => this.http.get<string[]>('/api/scripts/ids');

  videos = (channelId?: string) => this.http.get<Video[]>('/api/videos', channelId ? { params: { channelId } } : {});
  createVideo = (channelId: string, ideaId?: string, seriesId?: string) =>
    this.http.post<Video>('/api/videos', { channelId, ideaId: ideaId ?? null, seriesId: seriesId ?? null });
  deleteVideo = (id: string) => this.http.delete<void>(`/api/videos/${id}`);
  restoreVideo = (id: string) => this.http.post<Video>(`/api/videos/${id}/restore`, null);

  /** keepalive giúp lần lưu cuối vẫn tới nơi khi đóng tab. */
  updateVideo = (v: Video, keepalive = false) =>
    this.http.put<Video>(
      `/api/videos/${v.id}`,
      {
        version: v.version,
        title: v.title,
        stage: v.stage,
        publishDate: v.publishDate,
        scenes: v.scenes,
        caption: v.caption,
        tags: v.tags,
        facts: v.facts,
        sources: v.sources,
        aiDraft: v.aiDraft,
        credits: v.credits,
        doneChecks: v.doneChecks,
        posts: v.posts,
        speciesId: v.speciesId,
        hookType: v.hookType,
        seriesId: v.seriesId,
        episodeNo: v.episodeNo,
      },
      { keepalive },
    );

  schedule = (channelId: string, from: string, includeScripts: boolean) =>
    this.http.post<ScheduleResult>('/api/schedule', { channelId, from, includeScripts });
  undoSchedule = (result: ScheduleResult) => this.http.post<void>('/api/schedule/undo', result);

  channels = () => this.http.get<Channel[]>('/api/channels');
  saveChannel = (channel: Channel) =>
    this.http.put<Channel>(`/api/channels/${channel.id}`, channel);
  createChannel = (name: string) => this.http.post<Channel>('/api/channels', { name });
  /** Xóa là lưu trữ, không mất dữ liệu cũ. */
  archiveChannel = (id: string) => this.http.delete<void>(`/api/channels/${id}`);
  stats = () => this.http.get<Stats>('/api/stats');

  series = (channelId: string) => this.http.get<Series[]>('/api/series', { params: { channelId } });
  addSeries = (request: SeriesRequest) => this.http.post<Series>('/api/series', request);
  saveSeries = (id: string, request: SeriesRequest) => this.http.put<Series>(`/api/series/${id}`, request);
  archiveSeries = (id: string) => this.http.delete<void>(`/api/series/${id}`);

  jobs = (active?: boolean) =>
    this.http.get<Job[]>('/api/jobs', active ? { params: { active } } : {});
  cancelJob = (id: string) => this.http.post<void>(`/api/jobs/${id}/cancel`, null);
  retryJob = (id: string) => this.http.post<Job>(`/api/jobs/${id}/retry`, null);

  media = (kind?: MediaKind) => this.http.get<Media[]>('/api/media', kind ? { params: { kind } } : {});
  mediaOne = (id: string) => this.http.get<Media>(`/api/media/${id}`);
  uploadMedia = (file: File, kind: MediaKind) => {
    const body = new FormData();
    body.append('file', file, file.name);
    body.append('kind', kind);
    return this.http.post<Media>('/api/media', body, { reportProgress: true, observe: 'events' });
  };
  patchMedia = (id: string, patch: MediaPatch) => this.http.patch<Media>(`/api/media/${id}`, patch);
  deleteMedia = (id: string) => this.http.delete<void>(`/api/media/${id}`);
  restoreMedia = (id: string) => this.http.post<Media>(`/api/media/${id}/restore`, null);

  edit = (videoId: string) => this.http.get<Edit>(`/api/videos/${videoId}/edit`);
  saveEditSettings = (videoId: string, settings: EditSettings) =>
    this.http.put<Edit>(`/api/videos/${videoId}/edit/settings`, settings);
  saveSceneClips = (videoId: string, sceneId: string, clips: Clip[]) =>
    this.http.put<Edit>(`/api/videos/${videoId}/scenes/${sceneId}/clips`, clips);
  subtitlesUrl = (videoId: string) => `/api/videos/${videoId}/subtitles.srt`;

  renders = (videoId: string) => this.http.get<Render[]>(`/api/videos/${videoId}/renders`);
  createRender = (videoId: string, profile: RenderProfile) =>
    this.http.post<Render>(`/api/videos/${videoId}/renders`, { profile });
  packageUrl = (videoId: string) => `/api/videos/${videoId}/package.zip`;
  calendarUrl = (videoId: string) => `/api/videos/${videoId}/calendar.ics`;
  downloadRenderFile = (assetId: string) =>
    this.http.get(`/api/media/${assetId}/content`, { responseType: 'blob', reportProgress: true, observe: 'events' });

  sceneVoice = (videoId: string) => this.http.get<SceneVoice[]>(`/api/videos/${videoId}/voice`);
  uploadVoice = (videoId: string, sceneId: string, file: Blob, fileName: string, narration: string, origin: 'recording' | 'upload') => {
    const body = new FormData();
    body.append('file', file, fileName);
    body.append('narration', narration);
    body.append('origin', origin);
    return this.http.post<Media>(`/api/videos/${videoId}/scenes/${sceneId}/voice`, body);
  };
  selectVoice = (takeId: string) => this.http.post<VoiceTake>(`/api/voice/${takeId}/select`, null);
  deleteVoice = (takeId: string) => this.http.delete<void>(`/api/voice/${takeId}`);

  footageProviders = () => this.http.get<FootageProviderStatus[]>('/api/footage/providers');
  footageSearch = (provider: string, q: string, orientation: string | null, page = 1) =>
    this.http.get<FootageResult[]>('/api/footage/search', {
      params: { provider, q, page, ...(orientation ? { orientation } : {}) },
    });
  importFootage = (provider: string, externalId: string) =>
    this.http.post<Media>('/api/footage/import', { provider, externalId });

  ttsVoices = () => this.http.get<TtsVoiceInfo[]>('/api/tts/voices');
  ttsUsage = () => this.http.get<TtsUsage>('/api/tts/usage');
  ttsPreview = (text: string, voice: string, rate: number) =>
    this.http.post('/api/tts/preview', { text, voice, rate }, { responseType: 'blob' });
  ttsForVideo = (videoId: string, sceneIds?: string[], voice?: string, rate?: number) =>
    this.http.post<{ count: number }>(`/api/videos/${videoId}/voice/tts`, { sceneIds: sceneIds ?? null, voice, rate });

  authState = () => this.http.get<AuthState>('/api/auth/state');
  authSetup = (code: string, username: string, displayName: string, password: string) =>
    this.http.post<User>('/api/auth/setup', { code, username, displayName, password });
  login = (username: string, password: string) => this.http.post<User>('/api/auth/login', { username, password });
  logout = () => this.http.post<void>('/api/auth/logout', null);
  changePassword = (currentPassword: string, newPassword: string) =>
    this.http.post<void>('/api/auth/password', { currentPassword, newPassword });

  users = () => this.http.get<User[]>('/api/users');
  addUser = (username: string, displayName: string, password: string, role: UserRole) =>
    this.http.post<User>('/api/users', { username, displayName, password, role });
  updateUser = (id: string, patch: { displayName?: string; isDisabled?: boolean; newPassword?: string }) =>
    this.http.patch<User>(`/api/users/${id}`, patch);

  systemStatus = () => this.http.get<SystemStatus>('/api/system/status');

  accounts = (channelId: string) => this.http.get<Account[]>('/api/accounts', { params: { channelId } });
  connectUrl = (platform: Platform, channelId: string) => `/api/accounts/${platform}/connect?channelId=${channelId}`;
  disconnectAccount = (id: string) => this.http.delete<void>(`/api/accounts/${id}`);

  claims = (videoId: string) => this.http.get<Claim[]>(`/api/videos/${videoId}/claims`);
  acceptClaim = (id: string) => this.http.post<Claim>(`/api/claims/${id}/accept`, null);
  saveSourcePage = (url: string, text: string) => this.http.put<void>('/api/source-pages', { url, text });

  species = (q?: string) => this.http.get<Species[]>('/api/species', q ? { params: { q } } : {});
  addSpecies = (request: SpeciesRequest) => this.http.post<Species>('/api/species', request);
  saveSpecies = (id: string, request: SpeciesRequest) => this.http.put<Species>(`/api/species/${id}`, request);
  matchSpecies = (id: string) => this.http.post<Species>(`/api/species/${id}/match`, null);

  publications = (videoId: string) => this.http.get<Publication[]>(`/api/videos/${videoId}/publications`);
  publish = (videoId: string, request: PublishRequest) =>
    this.http.post<Publication>(`/api/videos/${videoId}/publications`, request);
  cancelPublication = (id: string) => this.http.post<Publication>(`/api/publications/${id}/cancel`, null);
  retryPublication = (id: string) => this.http.post<Publication>(`/api/publications/${id}/retry`, null);

  metrics = (videoId: string) => this.http.get<PlatformMetrics[]>(`/api/videos/${videoId}/metrics`);
  addMetric = (videoId: string, request: ManualMetricRequest) =>
    this.http.post<void>(`/api/videos/${videoId}/metrics`, request);
  syncMetrics = () => this.http.post<Job>('/api/metrics/sync', null);

  reportSummary = (channelId: string, ageHours?: number) =>
    this.http.get<ReportSummary>('/api/reports/summary', { params: { channelId, ...(ageHours ? { ageHours } : {}) } });
  weeklyReports = (channelId: string) =>
    this.http.get<WeeklyReport[]>('/api/reports/weekly', { params: { channelId } });
  saveLessons = (reportId: string, lessons: string[]) =>
    this.http.post<WeeklyReport>(`/api/reports/weekly/${reportId}/lessons`, { lessons });

  aiStatus = () => this.http.get<{ enabled: boolean; model: string }>('/api/ai/status');
  aiPrompt = (request: AiRequest) => this.http.post<AiPrompt>('/api/ai/prompt', request);
  aiRun = (request: AiRequest) => this.http.post<AiResult>('/api/ai/run', request);
  aiUsage = () => this.http.get<AiUsage>('/api/ai/usage');
  setAiBudget = (monthlyUsd: number) => this.http.put<void>('/api/ai/budget', { monthlyUsd });
}

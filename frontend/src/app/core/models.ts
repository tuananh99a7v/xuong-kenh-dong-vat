export type VideoStage = 'idea' | 'writing' | 'production' | 'ready' | 'posted';
export type Platform = 'youTube' | 'tikTok';

export interface SourceRef {
  name: string;
  url: string;
}

export interface Scene {
  id: string;
  narration: string;
  onScreenText: string;
  footage: string;
  keyword: string;
}

export interface FootageCredit {
  link: string;
  author: string;
  license: string;
}

export interface Idea {
  id: string;
  group: string;
  format: string;
  animal: string;
  englishName: string;
  scientificName: string;
  hook: string;
  fact: string;
  caution: string;
  angle: string;
  keywords: string[];
  sources: SourceRef[];
  origin: 'seed' | 'me' | 'claude';
  isChecked: boolean;
  isBreaking: boolean;
  /** Gắn tự động theo tên khoa học trùng với một loài đã có (prompt 16). */
  speciesId: string | null;
  createdAt: string;
}

export interface NewIdea {
  hook: string;
  animal: string;
  fact: string;
  group: string;
  sourceUrls: string[];
}

export interface Script {
  ideaId: string;
  group: string;
  title: string;
  footageNote: string;
  scenes: Scene[];
}

export interface VideoPost {
  platform: Platform;
  url: string | null;
  /** Số liệu chỉ để đọc từ prompt 19 — ghi qua api.addMetric, không gửi lên khi sửa video. */
  views: number | null;
  retention: number | null;
  likes: number | null;
  newFollowers: number | null;
  /** YouTube lấy từ snippet.publishedAt; TikTok đặt bằng lúc lần đầu lưu link, sửa tay được. */
  publishedAt: string | null;
}

export interface Video {
  id: string;
  version: number;
  channelId: string;
  ideaId: string | null;
  title: string;
  group: string;
  format: string;
  stage: VideoStage;
  publishDate: string | null;
  scenes: Scene[];
  caption: string;
  tags: string;
  facts: string;
  caution: string;
  personalPrompt: string;
  sources: SourceRef[];
  sourcesUnchecked: boolean;
  aiDraft: boolean;
  credits: FootageCredit[];
  /** Tính từ tác giả và giấy phép của clip đang dùng, chỉ đọc. */
  clipCredits: FootageCredit[];
  doneChecks: string[];
  posts: VideoPost[];
  /** Loài video đang nói tới (prompt 16). Có giá trị thì mục kiểm tra "loai" tự tính theo clip đã xác nhận. */
  speciesId: string | null;
  /** Kiểu câu mở đầu, chọn ở màn Kịch bản (prompt 19). Rỗng là chưa chọn. */
  hookType: string;
  /** Loạt video đang thuộc về (prompt 21), trống là video rời. */
  seriesId: string | null;
  /** Số tập trong loạt, lấy tự động lúc tạo, không dùng lại số của tập đã xóa. */
  episodeNo: number | null;
  createdAt: string;
  updatedAt: string;
}

/** Những trường của video mà giao diện được phép sửa. */
export type VideoPatch = Partial<
  Pick<
    Video,
    | 'title'
    | 'stage'
    | 'publishDate'
    | 'scenes'
    | 'caption'
    | 'tags'
    | 'facts'
    | 'sources'
    | 'aiDraft'
    | 'credits'
    | 'doneChecks'
    | 'posts'
    | 'speciesId'
    | 'hookType'
    | 'seriesId'
    | 'episodeNo'
  >
>;

export interface Channel {
  id: string;
  name: string;
  angle: string;
  /** 0 là Chủ nhật. */
  postDays: number[];
  /** Dạng HH:mm:ss. */
  postTime: string;
  /** Số tiếng đọc được trong một giây. */
  pace: number;
  /** Tên giọng máy, rỗng là chưa chọn. */
  ttsVoice: string;
  ttsRate: number;
}

export interface TtsVoiceInfo {
  shortName: string;
  displayName: string;
  locale: string;
  gender: string;
}

export interface TtsUsage {
  characters: number;
  freeTierLimit: number;
}

export type MediaKind = 'video' | 'image' | 'audio' | 'render';
export type MediaOrigin = 'upload' | 'recording' | 'tts' | 'pexels' | 'pixabay' | 'commons' | 'render';
export type MediaStatus = 'processing' | 'ready' | 'failed';

export interface Media {
  id: string;
  kind: MediaKind;
  origin: MediaOrigin;
  status: MediaStatus;
  title: string;
  bytes: number;
  width: number | null;
  height: number | null;
  durationMs: number | null;
  author: string;
  authorUrl: string;
  license: string;
  licenseUrl: string;
  sourceUrl: string;
  error: string;
  createdAt: string;
}

export interface MediaPatch {
  title?: string;
  author?: string;
  authorUrl?: string;
  license?: string;
  licenseUrl?: string;
}

export type ClipFit = 'cover' | 'blur';

export interface Clip {
  assetId: string;
  inMs: number;
  durationMs: number | null;
  fit: ClipFit;
  focusX: number;
  speciesOk: boolean;
}

export interface EditSettings {
  pauseMs: number;
  showSubtitles: boolean;
  showOnScreenText: boolean;
  musicAssetId: string | null;
  musicDb: number;
}

export interface EditScene {
  sceneId: string;
  voiceMs: number;
  frames: number;
  clips: Clip[];
  problems: string[];
}

export interface Edit {
  settings: EditSettings;
  scenes: EditScene[];
  totalMs: number;
  canRender: boolean;
}

export type RenderProfile = 'draft' | 'final';

export interface Render {
  id: string;
  profile: RenderProfile;
  jobId: string | null;
  assetId: string | null;
  isOutdated: boolean;
  createdAt: string;
}

export interface VoiceTake {
  id: string;
  assetId: string;
  origin: MediaOrigin;
  status: MediaStatus;
  durationMs: number | null;
  isSelected: boolean;
  isStale: boolean;
  createdAt: string;
}

/** isStale: lời đọc đã đổi sau khi thu. */
export interface SceneVoice {
  sceneId: string;
  takes: VoiceTake[];
}

export type JobStatus = 'queued' | 'running' | 'done' | 'failed' | 'canceled';

export interface Job {
  id: string;
  type: string;
  status: JobStatus;
  videoId: string | null;
  progress: number;
  message: string;
  error: string;
  createdAt: string;
  finishedAt: string | null;
}

export interface ScheduleResult {
  created: string[];
  scheduled: string[];
}

export interface StatRow {
  key: string;
  averageViews: number;
  videos: number;
}

export interface Stats {
  videosWithViews: number;
  best: { id: string; title: string; views: number } | null;
  byGroup: StatRow[];
  byFormat: StatRow[];
  byPlatform: StatRow[];
}

export interface FootageProviderStatus {
  provider: string;
  enabled: boolean;
}

export interface FootageResult {
  provider: string;
  externalId: string;
  title: string;
  author: string;
  authorUrl: string;
  license: string;
  licenseUrl: string;
  sourceUrl: string;
  previewUrl: string;
  thumbUrl: string;
  width: number;
  height: number;
  durationMs: number | null;
  isImage: boolean;
  alreadyInLibrary: boolean;
}

export type UserRole = 'owner' | 'editor';

export interface User {
  id: string;
  username: string;
  displayName: string;
  role: UserRole;
  isDisabled: boolean;
}

export interface AuthState {
  needsSetup: boolean;
  user: User | null;
}

export type AiTask = 'script' | 'hooks' | 'ideas' | 'names' | 'verify' | 'report';

export interface AiRequest {
  task: AiTask;
  channelId: string;
  videoId?: string;
  topic?: string;
  answer?: string;
  /** Báo cáo tuần đang xin nhận xét (prompt 20), chỉ dùng khi task là 'report'. */
  reportId?: string;
}

export interface AiPrompt {
  prompt: string;
  needsWeb: boolean;
}

export interface NameSuggestion {
  name: string;
  intro: string;
}

export type AiRunStatus = 'running' | 'done' | 'failed';

export interface AiRun {
  id: string;
  task: AiTask;
  model: string;
  status: AiRunStatus;
  inputTokens: number;
  cacheWriteTokens: number;
  cacheReadTokens: number;
  outputTokens: number;
  webSearches: number;
  costUsd: number;
  /** false là model chưa có giá cấu hình, costUsd là 0 vì không tính được chứ không phải thật sự miễn phí. */
  priceKnown: boolean;
  error: string;
  createdAt: string;
}

export interface AiTaskUsage {
  task: AiTask;
  count: number;
  costUsd: number;
}

export interface AiUsage {
  monthCostUsd: number;
  monthCount: number;
  monthlyBudgetUsd: number;
  byTask: AiTaskUsage[];
  recent: AiRun[];
}

export interface AiResult {
  video?: Video | null;
  hooks?: string[] | null;
  ideas?: Idea[] | null;
  names?: NameSuggestion[] | null;
  claims?: Claim[] | null;
  report?: string[] | null;
}

export interface MediaKindSize {
  kind: MediaKind;
  bytes: number;
}

export interface BackupInfo {
  at: string;
  bytes: number;
}

export interface SystemStatus {
  freeBytes: number;
  byKind: MediaKindSize[];
  lastBackup: BackupInfo | null;
  stuckJobs: number;
}

export type AccountStatus = 'active' | 'needsLogin';

/** Không bao giờ có khóa, kể cả đã mã hóa. */
export interface Account {
  id: string;
  channelId: string;
  platform: Platform;
  externalId: string;
  displayName: string;
  status: AccountStatus;
}

export type PublishMode = 'schedule' | 'now' | 'inbox';
export type PublicationStatus =
  | 'queued'
  | 'uploading'
  | 'processing'
  | 'scheduled'
  | 'inbox'
  | 'published'
  | 'failed'
  | 'canceled';

export interface PublishRequest {
  platform: Platform;
  mode: PublishMode;
  renderId: string;
  title: string;
  description: string;
  tags: string[];
  publishAt: string | null;
  madeForKids: boolean;
  syntheticMedia: boolean;
  paidPromotion: boolean;
}

export interface Publication {
  id: string;
  platform: Platform;
  mode: PublishMode;
  status: PublicationStatus;
  title: string;
  publishAt: string | null;
  externalUrl: string;
  error: string;
  jobId: string | null;
  updatedAt: string;
}

export interface Lookalike {
  name: string;
  howToTell: string;
}

export interface Species {
  id: string;
  viName: string;
  englishName: string;
  scientificName: string;
  /** Rỗng khi chưa đối chiếu hay GBIF không khớp. */
  acceptedName: string;
  /** EXACT, VARIANT, FUZZY, NONE... rỗng là chưa đối chiếu. */
  matchType: string;
  lookalikes: Lookalike[];
  checkedAt: string | null;
}

export interface SpeciesRequest {
  viName: string;
  englishName: string;
  scientificName: string;
  lookalikes: Lookalike[];
}

export type Verdict = 'supported' | 'partial' | 'missing' | 'wrong';

export interface Claim {
  id: string;
  sceneId: string;
  text: string;
  sourceUrl: string;
  quote: string;
  /** Null là trang nguồn chưa đọc được, chưa đối chiếu được. */
  quoteFound: boolean | null;
  verdict: Verdict;
  note: string;
  isAccepted: boolean;
  /** Lời đọc của cảnh đã đổi sau lần kiểm chứng này, "Lời đã đổi, kiểm tra lại". */
  isStale: boolean;
}

export interface MetricPoint {
  capturedAt: string;
  /** Tính từ publishedAt, trống nếu chưa biết giờ đăng. */
  ageHours: number | null;
  views: number | null;
  engagedViews: number | null;
  likes: number | null;
  comments: number | null;
  shares: number | null;
  averageViewPercentage: number | null;
  averageViewSeconds: number | null;
  newFollowers: number | null;
  isManual: boolean;
}

/** Một điểm trên đường giữ chân: ratio là tỉ lệ thời lượng đã xem (0 đến 1), watching là mức xem so với
 * trung bình (1 là bằng trung bình kênh cùng loại video). */
export interface RetentionPoint {
  ratio: number;
  watching: number;
}

/** Một đoạn của một cảnh trên đường giữ chân, tính từ bản dựng đã đăng — không đổi dù kịch bản sửa sau đó. */
export interface SceneBoundary {
  sceneId: string;
  start: number;
  end: number;
}

export interface PlatformMetrics {
  platform: Platform;
  publishedAt: string | null;
  points: MetricPoint[];
  retention: RetentionPoint[];
  sceneBoundaries: SceneBoundary[];
}

export interface ManualMetricRequest {
  platform: Platform;
  views: number | null;
  retention: number | null;
  likes: number | null;
  newFollowers: number | null;
}

/** Dưới 5 video thì rankable là false — "chưa đủ để kết luận", không xếp hạng (prompt 20 mục 4). */
export interface ReportGroupRow {
  groupKey: string;
  medianViews: number | null;
  videoCount: number;
  ranked: boolean;
}

export interface ReportDimension {
  dimension: 'group' | 'format' | 'hookType' | 'length' | 'weekday';
  youTube: ReportGroupRow[];
  tikTok: ReportGroupRow[];
}

export interface ReportSummary {
  ageHours: number;
  dimensions: ReportDimension[];
}

export interface ReportVideoNumbers {
  id: string;
  title: string;
  platform: Platform;
  views: number | null;
}

export interface ReportDropNumbers {
  videoId: string;
  videoTitle: string;
  platform: Platform;
  startRatio: number;
  endRatio: number;
  dropPercent: number;
}

export interface WeeklyNumbers {
  videosPublished: number;
  videosScheduled: number;
  bestVideo: ReportVideoNumbers | null;
  worstVideo: ReportVideoNumbers | null;
  worstDrop: ReportDropNumbers | null;
}

export interface WeeklyReport {
  id: string;
  weekStart: string;
  numbers: WeeklyNumbers;
  lessons: string[];
  createdAt: string;
}

/** Loạt video có khuôn chung (prompt 21). */
export interface Series {
  id: string;
  channelId: string;
  name: string;
  description: string;
  format: string;
  opening: string;
  closing: string;
  nextEpisode: number;
}

export interface SeriesRequest {
  channelId: string;
  name: string;
  description: string;
  format: string;
  opening: string;
  closing: string;
}

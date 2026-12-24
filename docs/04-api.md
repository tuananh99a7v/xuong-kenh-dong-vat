# 04. API

Mọi đường dẫn bắt đầu bằng `/api`. JSON camelCase, enum camelCase, giờ dạng ISO 8601 có múi giờ. Lỗi là ProblemDetails, `title` là câu tiếng Việt.

Mã trả về dùng chung: 200, 201 khi tạo, 202 khi đã xếp việc nền, 204 khi không có gì để trả, 400 dữ liệu sai, 401 chưa đăng nhập, 403 không đủ quyền, 404 không thấy, 409 xung đột, 422 không làm được với dữ liệu này, 429 quá lượt, 507 hết chỗ trên ổ.

Cột "Ai": **M** là mọi người đã đăng nhập, **C** là chỉ chủ kênh, **K** là không cần đăng nhập. Trước prompt 10 chưa có đăng nhập nên mọi đường dẫn đều mở.

## 1. Đang có và giữ nguyên

| Đường dẫn | Ghi chú |
| --- | --- |
| `GET /api/health` | K. Thêm `role` từ prompt 03 |
| `GET /api/ideas`, `POST /api/ideas` | |
| `POST /api/ideas/{id}/check`, `DELETE /api/ideas/{id}`, `POST /api/ideas/{id}/restore` | |
| `GET /api/scripts`, `GET /api/scripts/ids` | |
| `GET /api/videos/{id}`, `PUT /api/videos/{id}`, `DELETE /api/videos/{id}`, `POST /api/videos/{id}/restore` | `PUT` trả 409 kèm bản mới nhất khi `version` cũ |
| `POST /api/schedule/undo` | |
| `GET /api/ai/status`, `POST /api/ai/prompt`, `POST /api/ai/run` | |

## 2. Đường dẫn mới hoặc đổi

| Prompt | Đường dẫn | Ai | Việc |
| --- | --- | --- | --- |
| 02 | `GET /api/channels` | M | Danh sách `ChannelDto` |
| 02 | `PUT /api/channels/{id}` | M | Thay cho `/api/settings`, đường dẫn cũ bị xóa |
| 02 | `GET /api/videos?channelId=` | M | Lọc theo kênh |
| 02 | `POST /api/videos` | M | Thêm `channelId` bắt buộc |
| 02 | `POST /api/schedule` | M | Thêm `channelId` bắt buộc |
| 02 | `GET /api/stats?channelId=` | M | Lọc theo kênh |
| 03 | `GET /api/jobs?videoId=&active=` | M | 50 việc mới nhất |
| 03 | `GET /api/jobs/{id}` | M | |
| 03 | `POST /api/jobs/{id}/cancel` | M | 204, dừng trong 25 giây. Từ prompt 14 từ chối việc đăng |
| 03 | `POST /api/jobs/{id}/retry` | M | Chỉ với việc `failed`, `canceled`. Từ prompt 14 từ chối việc đăng |
| 03 | `GET /api/jobs/events` | M | SSE, sự kiện `job` mang `JobDto` |
| 03 | `POST /api/dev/echo` | M | Chỉ có khi `Development` |
| 04 | `GET /api/media?kind=&q=&before=` | M | 40 tệp mỗi lần, `before` là mã tệp cuối trang trước |
| 04 | `POST /api/media` | M | multipart `file` + `MediaForm`, trả 202 `MediaDto` |
| 04 | `GET /api/media/{id}` | M | |
| 04 | `PATCH /api/media/{id}` | M | Sửa tên, tác giả, giấy phép |
| 04 | `DELETE /api/media/{id}` | M | 409 kèm danh sách video đang dùng |
| 04 | `GET /api/media/{id}/content?variant=` | M | `original`, `preview`, `thumb`; hỗ trợ Range |
| 05 | `GET /api/videos/{id}/voice` | M | `SceneVoiceDto[]` |
| 05 | `POST /api/videos/{id}/scenes/{sceneId}/voice` | M | multipart `file`, `narration`, `origin`; trả 202 |
| 05 | `POST /api/voice/{takeId}/select` | M | |
| 05 | `DELETE /api/voice/{takeId}` | M | |
| 06 | `GET /api/videos/{id}/edit` | M | `EditDto` |
| 06 | `PUT /api/videos/{id}/edit/settings` | M | `EditSettingsDto` |
| 06 | `PUT /api/videos/{id}/scenes/{sceneId}/clips` | M | Thay toàn bộ clip của cảnh |
| 06 | `GET /api/videos/{id}/subtitles.srt` | M | |
| 07 | `POST /api/videos/{id}/renders` | M | `{ "profile": "draft" }` hoặc `final`, trả 202 `RenderDto` |
| 07 | `GET /api/videos/{id}/renders` | M | |
| 07 | `GET /api/videos/{id}/package.zip` | M | Gói dựng |
| 08 | `GET /api/footage/providers` | M | Kho nào đã có khóa |
| 08 | `GET /api/footage/search?provider=&q=&orientation=&page=` | M | `FootageResult[]` |
| 08 | `POST /api/footage/import` | M | `{ provider, externalId }`, trả 202 `MediaDto` |
| 09 | `GET /api/tts/voices` | M | Giọng `vi-VN`, nhớ 24 giờ |
| 09 | `GET /api/tts/usage` | M | |
| 09 | `POST /api/tts/preview` | M | `{ text, voice, rate }`, tối đa 200 ký tự, trả âm thanh |
| 09 | `POST /api/videos/{id}/voice/tts` | M | `{ sceneIds?, voice?, rate? }`, trả 202 |
| 10 | `GET /api/auth/state` | K | `{ needsSetup, user }` |
| 10 | `POST /api/auth/setup` | K | Chỉ khi chưa có người dùng |
| 10 | `POST /api/auth/login` | K | |
| 10 | `POST /api/auth/logout`, `POST /api/auth/password` | M | |
| 10 | `GET /api/users`, `POST /api/users`, `PATCH /api/users/{id}` | C | |
| 11 | `GET /api/videos/{id}/calendar.ics` | M | Lịch nhắc đăng |
| 12 | `GET /api/system/status` | C | Ổ đĩa, bản sao lưu cuối, việc bị kẹt |
| 13 | `GET /api/accounts?channelId=` | M | `AccountDto[]`, không có token |
| 13 | `GET /api/accounts/{platform}/connect?channelId=` | C | Chuyển sang trang cho phép |
| 13 | `GET /api/accounts/{platform}/callback` | C | Nền tảng gọi về |
| 13 | `DELETE /api/accounts/{id}` | C | Ngắt nối, thu hồi khóa |
| 14 | `GET /api/videos/{id}/publications` | M | |
| 14 | `POST /api/videos/{id}/publications` | C | `PublishRequest`, trả 202 |
| 14 | `POST /api/publications/{id}/cancel`, `POST /api/publications/{id}/retry` | C | |
| 15 | `GET /api/app-settings`, `PUT /api/app-settings` | C | `{ tikTokInboxEnabled }` |
| 16 | `GET /api/species?q=` | M | |
| 16 | `POST /api/species`, `PUT /api/species/{id}` | M | |
| 16 | `POST /api/species/{id}/match` | M | Đối chiếu GBIF |
| 17 | `GET /api/ai/usage` | M | Tháng này: tiền, số lần, theo việc |
| 17 | `PUT /api/ai/budget` | C | `{ monthlyUsd }` |
| 18 | `GET /api/videos/{id}/claims` | M | |
| 18 | `POST /api/claims/{id}/accept` | M | Bạn đã tự đọc nguồn |
| 18 | `PUT /api/source-pages` | M | `{ url, text }` khi trang không đọc tự động được |
| 19 | `GET /api/videos/{id}/metrics` | M | Các mốc và đường giữ chân |
| 19 | `POST /api/videos/{id}/metrics` | M | Nhập tay một mốc |
| 19 | `POST /api/metrics/sync` | M | `{ channelId }`, trả 202 |
| 20 | `GET /api/reports/summary?channelId=&ageHours=` | M | So video cùng tuổi, mặc định 168 giờ |
| 20 | `GET /api/reports/weekly?channelId=` | M | |
| 20 | `POST /api/reports/weekly/{id}/lessons` | M | Nhờ Claude nhận xét |
| 21 | `POST /api/channels`, `DELETE /api/channels/{id}` | C | Xóa là lưu trữ |
| 21 | `GET /api/series?channelId=`, `POST /api/series` | M | |
| 21 | `PUT /api/series/{id}`, `DELETE /api/series/{id}` | M | Xóa là lưu trữ |
| 22 | `GET /api/questions?channelId=` | M | |
| 22 | `POST /api/questions/sync` | M | `{ channelId }`, trả 202 |
| 22 | `POST /api/questions/{id}/idea`, `DELETE /api/questions/{id}` | M | Xóa là ẩn |

Nối và đăng TikTok ở prompt 15 dùng lại đường dẫn của 13 và 14 với `platform` là `tikTok`.

## 3. Kiểu dữ liệu

`Scene`, `VideoDto`, `IdeaDto` giữ các trường hiện có và thêm trường ghi ở mục 4.

```csharp
public record ChannelDto(Guid Id, string Name, string Angle, List<int> PostDays, TimeOnly PostTime, double Pace,
    string TtsVoice, double TtsRate);                                   // hai trường Tts từ prompt 09

public record JobDto(Guid Id, string Type, JobStatus Status, Guid? VideoId, int Progress, string Message, string Error,
    DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt);

public record MediaForm(MediaKind Kind, string? Title, string? Author, string? AuthorUrl, string? License, string? LicenseUrl, string? SourceUrl);
public record MediaDto(Guid Id, MediaKind Kind, MediaOrigin Origin, MediaStatus Status, string Title, long Bytes, int? Width, int? Height,
    int? DurationMs, string Author, string AuthorUrl, string License, string LicenseUrl, string SourceUrl, string Error, DateTimeOffset CreatedAt);

public record VoiceTakeDto(Guid Id, Guid AssetId, MediaOrigin Origin, MediaStatus Status, int? DurationMs, bool IsSelected, bool IsStale, DateTimeOffset CreatedAt);
public record SceneVoiceDto(Guid SceneId, List<VoiceTakeDto> Takes);     // IsStale: lời đọc đã đổi sau khi thu

public record ClipDto(Guid AssetId, int InMs, int? DurationMs, ClipFit Fit, double FocusX, bool SpeciesOk);
public record EditSettingsDto(int PauseMs, bool ShowSubtitles, bool ShowOnScreenText, Guid? MusicAssetId, double MusicDb);
public record EditSceneDto(Guid SceneId, int VoiceMs, int Frames, List<ClipDto> Clips, List<string> Problems);
public record EditDto(EditSettingsDto Settings, List<EditSceneDto> Scenes, int TotalMs, bool CanRender);

public record RenderDto(Guid Id, RenderProfile Profile, Guid? JobId, Guid? AssetId, bool IsOutdated, DateTimeOffset CreatedAt);

public record FootageResult(string Provider, string ExternalId, string Title, string Author, string AuthorUrl, string License, string LicenseUrl,
    string SourceUrl, string PreviewUrl, string ThumbUrl, int Width, int Height, int? DurationMs, bool IsImage, bool AlreadyInLibrary);

public record UserDto(Guid Id, string Username, string DisplayName, UserRole Role, bool IsDisabled);
public record AccountDto(Guid Id, Platform Platform, string DisplayName, AccountStatus Status);

public record PublishRequest(Platform Platform, PublishMode Mode, Guid RenderId, string Title, string Description, List<string> Tags,
    DateTimeOffset? PublishAt, bool MadeForKids, bool SyntheticMedia, bool PaidPromotion);
public record PublicationDto(Guid Id, Platform Platform, PublishMode Mode, PublicationStatus Status, string Title, DateTimeOffset? PublishAt,
    string ExternalUrl, string Error, Guid? JobId, DateTimeOffset UpdatedAt);

public record LookalikeDto(string Name, string HowToTell);
public record SpeciesDto(Guid Id, string ViName, string EnglishName, string ScientificName, string AcceptedName, string MatchType,
    List<LookalikeDto> Lookalikes, DateTimeOffset? CheckedAt);

public record ClaimDto(Guid Id, Guid SceneId, string Text, string SourceUrl, string Quote, bool? QuoteFound, Verdict Verdict, string Note,
    bool IsAccepted, bool IsStale);

public record MetricPoint(DateTimeOffset CapturedAt, int? AgeHours, long? Views, long? EngagedViews, long? Likes, long? Comments, long? Shares,
    double? AverageViewPercentage, double? AverageViewSeconds, long? NewFollowers, bool IsManual);
public record PlatformMetrics(Platform Platform, DateTimeOffset? PublishedAt, List<MetricPoint> Points, List<RetentionPoint> Retention);
public record RetentionPoint(double Ratio, double Watching);

public record SeriesDto(Guid Id, Guid ChannelId, string Name, string Description, string Format, string Opening, string Closing, int NextEpisode);
public record QuestionDto(Guid Id, Guid VideoId, string VideoTitle, string Text, int Likes, DateTimeOffset CommentedAt, string? IdeaId);
```

## 4. Trường thêm vào kiểu đang có

| Prompt | Kiểu | Trường |
| --- | --- | --- |
| 02 | `Scene` | `Guid Id` |
| 02 | `VideoDto` | `Guid ChannelId` |
| 02 | `CreateVideoRequest`, `ScheduleRequest`, `AiRequest` | `Guid ChannelId` |
| 06 | `VideoDto` | `List<FootageCredit> ClipCredits`, chỉ đọc |
| 16 | `IdeaDto`, `VideoDto`, `UpdateVideoRequest` | `Guid? SpeciesId` |
| 18 | `AiTask` | `Verify` |
| 18 | `AiResult` | `List<ClaimDto>? Claims` |
| 19 | `VideoDto`, `UpdateVideoRequest` | `string HookType` |
| 19 | `PostDto` | `DateTimeOffset? PublishedAt` |
| 20 | `AiTask` | `Report` |
| 21 | `VideoDto`, `UpdateVideoRequest` | `Guid? SeriesId`, `int? EpisodeNo` |
| 21 | `CreateVideoRequest` | `Guid? SeriesId` |

**Thêm trường vào `UpdateVideoRequest` thì phải sửa đủ bốn chỗ:** `updateVideo` trong `core/api.ts`, `VideoPatch` trong `core/models.ts`, `resolveConflict` trong `core/store.ts`, và hàm `update` trong `tests/api.test.mjs`. `PUT` thay cả video, nên quên một chỗ là mỗi lần tự lưu sẽ xóa trắng trường đó mà không có lỗi nào hiện ra. Mỗi trường mới cần một test: đặt giá trị, sửa tiêu đề, giá trị vẫn còn.

`UpdateVideoRequest` nhận cảnh kèm `Id`. Máy chủ sinh mã cho cảnh có `Id` trống và trả 400 nếu trong một video có hai cảnh trùng mã.

Từ prompt 19, `posts` trong `PUT /api/videos/{id}` chỉ còn dùng `platform`, `url` và `publishedAt`. Số liệu ghi qua `POST /api/videos/{id}/metrics`, và `video_posts` giữ số mới nhất.

## 5. Enum

| Tên | Giá trị |
| --- | --- |
| `JobStatus` | `queued`, `running`, `done`, `failed`, `canceled` |
| `MediaKind` | `video`, `image`, `audio`, `render` |
| `MediaOrigin` | `upload`, `recording`, `tts`, `pexels`, `pixabay`, `commons`, `render` |
| `MediaStatus` | `processing`, `ready`, `failed` |
| `ClipFit` | `cover`, `blur` |
| `RenderProfile` | `draft`, `final` |
| `UserRole` | `owner`, `editor` |
| `AccountStatus` | `active`, `needsLogin` |
| `PublishMode` | `schedule`, `now`, `inbox` |
| `PublicationStatus` | `queued`, `uploading`, `processing`, `scheduled`, `inbox`, `published`, `failed`, `canceled` |
| `Verdict` | `supported`, `partial`, `missing`, `wrong` |

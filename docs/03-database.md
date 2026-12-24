# 03. Database

SQL đầy đủ của từng bước nằm trong `docs/schema/`. Đó là hình dạng đích. Trong mã vẫn tạo migration bằng EF Core rồi so lại với tệp SQL.

## 1. Sơ đồ

```mermaid
erDiagram
  channels ||--o{ videos : co
  channels ||--o{ series : co
  channels ||--o{ connected_accounts : noi
  channels ||--o{ weekly_reports : co
  series ||--o{ videos : gom
  species ||--o{ ideas : noi_ve
  species ||--o{ videos : noi_ve
  ideas ||--o{ videos : thanh
  videos ||--o{ voice_takes : giong
  videos ||--o{ scene_clips : canh
  videos ||--|| edit_settings : thiet_lap
  videos ||--o{ renders : xuat
  videos ||--o{ publications : dang
  videos ||--o{ claims : khang_dinh
  videos ||--o{ metric_snapshots : so_lieu
  videos ||--o{ video_posts : so_moi_nhat
  media_assets ||--o{ voice_takes : tep
  media_assets ||--o{ scene_clips : tep
  media_assets ||--o{ renders : tep
```

## 2. Bảng theo prompt

| Prompt | Tệp SQL | Bảng |
| --- | --- | --- |
| có sẵn | `00-hien-co.sql` | `ideas`, `script_templates`, `videos`, `video_posts`, `channel_settings` |
| 02 | `02-kenh-va-ma-canh.sql` | `channels`, bỏ `channel_settings` |
| 03 | `03-viec-nen.sql` | `jobs`, `recurring_jobs` |
| 04 | `04-kho-tep.sql` | `media_assets` |
| 05 | `05-giong-doc.sql` | `voice_takes` |
| 06 | `06-ban-dung.sql` | `scene_clips`, `edit_settings` |
| 07 | `07-ban-xuat.sql` | `renders` |
| 08 | `08-tim-canh.sql` | `footage_searches` |
| 09 | `09-giong-may.sql` | `tts_usage`, cột giọng trong `channels` |
| 10 | `10-dang-nhap.sql` | `users`, `audit_log`, `app_settings` |
| 13 | `13-noi-tai-khoan.sql` | `connected_accounts` |
| 14 | `14-dang-video.sql` | `publications` |
| 16 | `16-loai-vat.sql` | `species` |
| 17 | `17-so-ai.sql` | `ai_runs` |
| 18 | `18-kiem-chung.sql` | `claims`, `source_pages` |
| 19 | `19-so-lieu.sql` | `metric_snapshots`, `retention_curves` |
| 20 | `20-bao-cao.sql` | `weekly_reports` |
| 21 | `21-loat-video.sql` | `series` |
| 22 | `22-binh-luan.sql` | `viewer_questions` |

Prompt 01, 11, 12, 15 và 23 không thêm bảng.

## 3. Quy ước

- Tên bảng, cột `snake_case`. Tên khóa và chỉ mục theo mặc định của EF Core, trừ những chỉ mục có tên `ix_`, `ux_` trong tệp SQL.
- Enum lưu bằng tên C#, ví dụ `Queued`, `YouTube`. Chỉ mục có điều kiện (`WHERE status = 'Queued'`) phải viết đúng chữ này.
- `videos` xóa mềm 30 ngày như hiện nay. Bảng con xóa theo khi dọn hẳn.
- Cảnh nằm trong `videos.scenes` dạng `jsonb`. `voice_takes`, `scene_clips`, `claims` trỏ tới cảnh bằng `scene_id` mà không có khóa ngoại. Việc dọn mỗi đêm bỏ các dòng trỏ tới cảnh không còn, chỉ với video không sửa gì trong 7 ngày, để bấm Hoàn tác vẫn còn giọng và clip.

## 4. Vì sao giọng và clip không nằm trong jsonb của video

Màn soạn kịch bản lưu cả video sau mỗi lần gõ và so phiên bản bằng `xmin`. Việc nền ghi vào cùng dòng đó sẽ làm người đang gõ bị báo sửa chồng nhau. Tách bảng thì hai bên không đụng nhau.

## 5. Chuyển dữ liệu cũ

Prompt 02 đụng tới dữ liệu đang có. Ba điểm dễ sai:

- Khóa trong `jsonb` là `Narration`, `Name`, không phải `narration`. Thêm mã cảnh thì khóa là `Id`.
- Phải thêm `Id` cho cảnh trong cả `videos` lẫn `script_templates`. Nạp mẫu mới từ `Seed/scripts.json` cũng phải sinh mã.
- `Scene.Copy()` phải tạo mã mới, nếu không hai video từ cùng một kịch bản sẽ chung mã cảnh.

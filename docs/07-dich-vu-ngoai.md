# 07. Dịch vụ ngoài

Đọc trên trang chính thức ngày 24/12/2026. Trước khi làm prompt nào đụng tới dịch vụ nào, mở lại link đó vì điều khoản hay đổi.

## 1. YouTube

**Làm được:** tải lên, hẹn giờ công khai, đặt ảnh bìa Shorts, đọc số liệu và bình luận.

- Từ 02/11/2026, video tải lên từ project chưa kiểm duyệt không còn bị khóa ở chế độ riêng tư. Chỉ cần kiểm duyệt khi muốn thêm lượt gọi. Nhiều bài viết cũ vẫn nói ngược lại. ([lịch sử thay đổi](https://developers.google.com/youtube/v3/revision_history), [kiểm duyệt](https://developers.google.com/youtube/v3/guides/quota_and_compliance_audits))
- Mỗi ngày 100 lượt `videos.insert`, tính riêng. Các lệnh khác chung 10.000 đơn vị: đọc thường 1 đơn vị, sửa video hay đặt ảnh bìa 50. ([bảng tính](https://developers.google.com/youtube/v3/determine_quota_cost))
- Không gửi `privacyStatus` thì video thành **công khai**. App luôn gửi rõ `private`.
- Hẹn giờ bằng `status.publishAt`, chỉ đặt được khi video đang riêng tư và chưa từng công khai. ([video](https://developers.google.com/youtube/v3/docs/videos))
- Phải tự khai `hasPaidProductPlacement` từ 16/11/2026.
- Tải lên theo kiểu nối tiếp được: tạo phiên, gửi tệp, đứt thì hỏi đã nhận tới đâu rồi gửi tiếp. ([hướng dẫn](https://developers.google.com/youtube/v3/guides/using_resumable_upload_protocol))
- Số liệu chi tiết chậm 48 đến 72 giờ. Lượt xem gần thời gian thực lấy từ `videos.list`. Đường giữ chân lấy từng video một. ([Analytics](https://developers.google.com/youtube/analytics/channel_reports))

**Google cho phép app của bạn:** khi tạo project, chọn kiểu **Personal** nếu chỉ mình bạn dùng. Kiểu này không phải xác minh và không bị hết hạn đăng nhập sau 7 ngày. ([kiểu người dùng](https://support.google.com/cloud/answer/15544987))

- Đã chọn thì không đổi được, và chỉ tài khoản Google tạo project mới đăng nhập được.
- Trang của Google không nói rõ kênh thuộc Brand Account. Prompt 13 thử ngay việc này. Không được thì tạo project mới kiểu External rồi chuyển sang "In production"; nếu để ở "Testing" thì khóa hết hạn sau 7 ngày. ([trạng thái](https://support.google.com/cloud/answer/15549945))

Quyền xin: `youtube.upload`, `youtube.force-ssl`, `yt-analytics.readonly`.

## 2. TikTok

**Không làm được:** tự đăng công khai từ app tự dùng.

- App chưa kiểm duyệt chỉ đăng được ở chế độ chỉ mình tôi. TikTok nêu đích danh công cụ "đăng lên tài khoản của bạn hay nhóm bạn" là loại không được duyệt. ([quy định](https://developers.tiktok.com/doc/content-sharing-guidelines))
- Xét duyệt app cũng từ chối app dùng cá nhân. ([xét duyệt](https://developers.tiktok.com/docs/en/app-review-guidelines))

**Cách chính, luôn chạy:** mở trang Đăng trên điện thoại, bấm Gửi sang TikTok. Điện thoại mở bảng chia sẻ với tệp MP4, bạn chọn TikTok và đăng trong app của họ. Cần HTTPS và một lần bấm thật. ([Web Share](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share)) TikTok có hiện trong bảng chia sẻ hay không tùy máy, nên luôn có nút tải về và chép mô tả.

**Cách thử nghiệm (prompt 15):** đẩy bản nháp vào hộp thư TikTok bằng Sandbox.

- Sandbox cho thêm tối đa 10 tài khoản của bạn, không cần xét duyệt. Trang này chỉ nói Sandbox không đăng được video công khai, không nói rõ có nhận bản nháp hay không. ([Sandbox](https://developers.tiktok.com/docs/en/add-a-sandbox))
- Bản nháp phải do bạn hoàn tất trong TikTok, nhiều nhất 5 bản chưa đăng trong 24 giờ. ([tải lên hộp thư](https://developers.tiktok.com/doc/content-posting-api-get-started-upload-content))
- Kiểu đăng nhập Desktop nhận địa chỉ `http://localhost`. Mã PKCE của TikTok ở dạng hex, khác chuẩn chung. ([đăng nhập](https://developers.tiktok.com/doc/login-kit-desktop))
- Khóa truy cập sống 24 giờ, khóa gia hạn 365 ngày và có thể đổi sau mỗi lần gia hạn. ([khóa](https://developers.tiktok.com/docs/en/oauth-user-access-token-management))

Không chèn tên app, logo hay link vào video gửi lên TikTok.

## 3. Kho cảnh

| Kho | Khóa | Giới hạn | Phải làm |
| --- | --- | --- | --- |
| [Pexels](https://www.pexels.com/api/documentation/) | miễn phí | 200 lượt mỗi giờ, 20.000 mỗi tháng | Hiện link về Pexels, ghi tên tác giả khi có thể |
| [Pixabay](https://pixabay.com/api/docs/) | miễn phí | 100 lượt mỗi 60 giây | Nhớ kết quả 24 giờ, tải tệp về máy, hiện nguồn |
| Wikimedia Commons | không cần | Chưa đọc được trang giới hạn | Gửi `User-Agent` có tên app, chỉ lấy CC0, CC BY, CC BY-SA, phạm vi công cộng |

Kho cảnh hay trả về nhầm loài. App không tự tin kết quả tìm, luôn chờ bạn bấm "Đúng loài".

## 4. Giọng máy

Mặc định Azure Speech: gọi bằng khóa, có hai giọng Việt, gói F0 miễn phí 0,5 triệu ký tự mỗi tháng. 10 kịch bản có sẵn dài từ 457 đến 598 ký tự lời đọc. ([REST](https://learn.microsoft.com/en-au/Azure/ai-services/speech-service/rest-text-to-speech), [giá](https://azure.microsoft.com/en-gb/pricing/details/speech/))

- Lấy danh sách giọng từ API, không ghi cứng tên giọng.
- Giọng Google Chirp 3 HD có tiếng Việt và miễn phí 1 triệu ký tự mỗi tháng, nhưng phải bật thanh toán và dùng khóa dịch vụ. ([giá](https://cloud.google.com/text-to-speech/pricing)) Mã đi qua `ITtsProvider` nên thêm sau được.
- ElevenLabs bản miễn phí không cho dùng thương mại. ([điều khoản](https://elevenlabs.io/docs/overview/capabilities/text-to-speech.md))

Giọng bạn tự thu vẫn là lựa chọn chính. YouTube không trả tiền cho nội dung làm hàng loạt theo khuôn chung, và giọng cùng ý kiến riêng của bạn là phần khó bị coi là hàng loạt. ([chính sách](https://support.google.com/youtube/answer/1311392?hl=en))

## 5. Tên loài: GBIF

- Đối chiếu bằng `GET https://api.gbif.org/v2/species/match?scientificName=`, phần lớn lệnh đọc không cần khóa. Bản `v1` đã bị đánh dấu cũ. ([API](https://techdocs.gbif.org/en/openapi/))
- Chưa đọc được tài liệu về dạng dữ liệu trả về của `v2`. Prompt 16 gọi thử rồi mới viết mã.

## 6. Claude

- Mặc định không cần khóa: app đưa câu lệnh để bạn chép sang ứng dụng Claude rồi dán câu trả lời.
- Có `ANTHROPIC_API_KEY` thì gọi thẳng, tính tiền riêng. Giá của `claude-opus-5-6` là 4 USD cho 1 triệu token vào, 20 USD cho 1 triệu token ra; tìm web 10 USD cho 1.000 lượt. Giá để trong cấu hình, xem lại ở [trang giá](https://platform.claude.com/docs/en/about-claude/pricing).
- Mã gọi Claude hiện có đã xử lý từ chối, tạm dừng và hết giờ. Chỉ mở rộng, không viết lại.

## 7. Bạn phải tự làm

Trợ lý lập trình không làm thay được những việc này:

| Việc | Trước prompt |
| --- | --- |
| Lấy khóa Pexels, Pixabay | 08 |
| Tạo tài nguyên Azure Speech, chọn gói F0 | 09 |
| Cài Tailscale trên máy tính và điện thoại | 11 |
| Tạo project Google, bật YouTube Data API và Analytics API | 13 |
| Tạo app TikTok và Sandbox (nếu muốn thử) | 15 |
| Nạp tiền Claude API (nếu muốn gọi thẳng) | 17 |

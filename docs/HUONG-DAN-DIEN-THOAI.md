# Mở app trên điện thoại, mọi lúc mọi nơi

Dùng [Tailscale](https://tailscale.com/) để mở app từ điện thoại qua HTTPS thật, ở bất kỳ đâu có mạng
(không cần cùng Wi-Fi với máy tính). Tailscale tạo một mạng riêng chỉ giữa các máy của bạn, không mở
cổng nào ra Internet công cộng.

## Chuẩn bị

1. Cài Tailscale trên máy tính đang chạy app: <https://tailscale.com/download>.
2. Cài ứng dụng Tailscale trên điện thoại (App Store / Google Play) và đăng nhập **cùng một tài khoản**
   với máy tính.

## Mở cổng 8080 qua Tailscale

Trên máy tính đang chạy `docker compose up -d`:

```bash
tailscale serve 8080
```

Lần đầu chạy, Tailscale hỏi có đồng ý bật chứng chỉ HTTPS cho máy này không (dùng chứng chỉ của
Let's Encrypt qua tên miền `*.ts.net` riêng của mạng bạn) — đồng ý.

Lệnh này không trả về ngay mà giữ chạy, in ra địa chỉ dạng:

```
https://<tên-máy>.<tên-mạng>.ts.net (tailnet only)
|-- proxy http://127.0.0.1:8080
```

Ghi lại địa chỉ `https://...ts.net` đó.

**Không dùng `tailscale funnel`** — Funnel mở ra Internet công cộng, còn `serve` chỉ mở trong mạng riêng
của bạn (đúng theo `docs/08` mục 8: "Chỉ qua Tailscale... không dùng Tailscale Funnel").

## Chạy nền

Đóng cửa sổ dòng lệnh thì `tailscale serve` cũng tắt theo. Muốn nó tự chạy cùng máy tính, xem hướng dẫn
chính thức của Tailscale cho từng hệ điều hành:

- Linux (chạy như một dịch vụ systemd): <https://tailscale.com/kb/1242/tailscale-serve>
- macOS / Windows: Tailscale chạy sẵn như một ứng dụng nền, `tailscale serve` tự nhớ lại cấu hình khi máy khởi động lại.

Kiểm tra cấu hình đang bật: `tailscale serve status`. Tắt hẳn: `tailscale serve reset`.

## Mở trên điện thoại

1. Mở ứng dụng Tailscale trên điện thoại, chắc chắn đang **đã bật** (nối vào mạng riêng).
2. Mở trình duyệt, vào địa chỉ `https://<tên-máy>.<tên-mạng>.ts.net` đã ghi lại ở trên.
3. Đăng nhập như trên máy tính (xem mục "Đăng nhập" ở `README.md`).

### Cài như một ứng dụng (PWA)

Trình duyệt điện thoại sẽ cho "Thêm vào Màn hình chính" / "Install app" (Safari: nút Chia sẻ → Thêm vào
MH chính; Chrome: nút ⋮ → Cài đặt ứng dụng). App mở không có thanh địa chỉ, giống ứng dụng cài từ kho,
nhưng không có thông báo đẩy và không mở được khi mất mạng — vẫn cần mạng để dùng.

## Vì sao không mở thẳng qua Wi-Fi nhà bằng HTTP (`WEB_BIND=0.0.0.0`)

Cách đó (xem `README.md` mục "Mở trên điện thoại") chỉ dùng được khi điện thoại **cùng Wi-Fi** với máy
tính. Tailscale dùng được ở bất kỳ đâu (4G, Wi-Fi quán cà phê, ...) và luôn là HTTPS thật — cookie đăng
nhập chỉ đánh dấu `Secure` khi đi qua HTTPS, nên các API cần đăng nhập mượt hơn qua Tailscale.

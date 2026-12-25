#!/bin/sh
# Chạy trong container postgres:18-alpine (xem dịch vụ "backup" trong docker-compose.yml).
# Mỗi đêm 02:30 giờ Việt Nam: pg_dump ra tệp tạm, tự đọc lại thử bằng pg_restore (bắt được tệp
# ghi dở/bị cắt) rồi mới đổi tên thành bản chính thức, giữ 14 bản mới nhất.
set -eu

HOST=db
DB=xuong_kenh
DBUSER=xuong_kenh
OUT=/sao-luu
KEEP=14

mkdir -p "$OUT"

sao_luu() {
    ts=$(date +%Y%m%d-%H%M%S)
    tmp="$OUT/.tam-$ts.dump"
    final="$OUT/xuong-kenh-$ts.dump"

    echo "[$(date -Iseconds)] Bắt đầu sao lưu"
    if ! pg_dump -h "$HOST" -U "$DBUSER" -Fc -f "$tmp" "$DB"; then
        echo "[$(date -Iseconds)] pg_dump lỗi, bỏ tệp tạm"
        rm -f "$tmp"
        return 1
    fi

    # Đọc hết tệp (không chỉ phần đầu như --list) để chắc chắn không bị cụt giữa chừng.
    if ! pg_restore -f /dev/null "$tmp" 2>/tmp/pg_restore_err; then
        echo "[$(date -Iseconds)] Tệp sao lưu đọc lại không được, bỏ: $(cat /tmp/pg_restore_err)"
        rm -f "$tmp"
        return 1
    fi

    mv "$tmp" "$final"
    echo "[$(date -Iseconds)] Sao lưu xong: $final ($(du -h "$final" | cut -f1))"

    ls -1t "$OUT"/xuong-kenh-*.dump 2>/dev/null | tail -n "+$((KEEP + 1))" | while IFS= read -r old; do
        rm -f "$old"
        echo "[$(date -Iseconds)] Xóa bản cũ quá $KEEP bản gần nhất: $old"
    done
}

gio_ban_sao_luu_cuoi() {
    latest=$(ls -1t "$OUT"/xuong-kenh-*.dump 2>/dev/null | head -n1)
    if [ -z "$latest" ]; then
        echo 999999
        return
    fi
    now=$(date +%s)
    mtime=$(stat -c %Y "$latest" 2>/dev/null || stat -f %m "$latest")
    echo $(((now - mtime) / 3600))
}

# "once" (gọi tay để thử) chỉ sao lưu một lần rồi thoát, không chờ gì cả.
if [ "${1:-}" = "once" ]; then
    sao_luu
    exit $?
fi

if [ "$(gio_ban_sao_luu_cuoi)" -ge 24 ]; then
    echo "[$(date -Iseconds)] Bản mới nhất cũ hơn 24 giờ (hoặc chưa có), chạy ngay một lần"
    sao_luu || true
fi

last_run=""
while true; do
    today=$(date +%Y-%m-%d)
    now=$(date +%H:%M)
    if [ "$now" = "02:30" ] && [ "$last_run" != "$today" ]; then
        sao_luu || true
        last_run="$today"
    fi
    sleep 30
done

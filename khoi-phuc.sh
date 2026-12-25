#!/usr/bin/env bash
# Khôi phục một bản sao lưu (xem docs/09 mục 5). Luôn khôi phục vào MỘT DATABASE MỚI trước,
# kiểm tra xong mới hỏi có đổi tên thay cho database đang dùng không. Không bao giờ xóa database cũ.
set -euo pipefail
cd "$(dirname "$0")"

if [ $# -ne 1 ]; then
  echo "Dùng: ./khoi-phuc.sh sao-luu/<tên-tệp>.dump" >&2
  exit 1
fi

FILE="$1"
if [ ! -f "$FILE" ]; then
  echo "Không thấy tệp: $FILE" >&2
  exit 1
fi
BASENAME="$(basename "$FILE")"
IN_CONTAINER="/sao-luu/$BASENAME"

# Mọi "docker compose exec -T" bên dưới đọc từ /dev/null thay vì thừa hưởng stdin thật của script:
# nếu không, chúng tranh nhau đọc cùng một stdin với "read" ở cuối (hỏi xác nhận), làm "read" gặp EOF
# sớm và thoát ngay vì set -e, dừng cả script giữa chừng mà không hỏi được gì.

echo "Kiểm tra tệp sao lưu đọc được hết (bắt tệp ghi dở/bị cắt), chưa đụng gì tới database đang dùng..."
if ! docker compose exec -T db pg_restore -f /dev/null "$IN_CONTAINER" < /dev/null; then
  echo "Tệp sao lưu hỏng hoặc bị cắt dở, dừng lại. Database đang dùng không đổi gì." >&2
  exit 1
fi
echo "Tệp sao lưu đọc được hết, không bị cụt."

RESTORE_DB="xuong_kenh_khoi_phuc_$(date +%s)"
cleanup_on_error() {
  echo "Có lỗi, dọn database tạm \"$RESTORE_DB\"..." >&2
  docker compose exec -T db psql -U xuong_kenh -d postgres -c "DROP DATABASE IF EXISTS \"$RESTORE_DB\";" < /dev/null >/dev/null 2>&1 || true
}
trap cleanup_on_error ERR

echo "Dừng api, worker (không đụng database đang dùng)..."
docker compose stop api worker

echo "Khôi phục vào database mới \"$RESTORE_DB\"..."
docker compose exec -T db psql -U xuong_kenh -d postgres -c "CREATE DATABASE \"$RESTORE_DB\";" < /dev/null
docker compose exec -T db pg_restore -U xuong_kenh -d "$RESTORE_DB" --no-owner "$IN_CONTAINER" < /dev/null

echo
echo "Đếm vài bảng chính trong bản vừa khôi phục:"
docker compose exec -T db psql -U xuong_kenh -d "$RESTORE_DB" -c "
  SELECT 'videos' AS bang, count(*) AS so_dong FROM videos
  UNION ALL SELECT 'ideas', count(*) FROM ideas
  UNION ALL SELECT 'media_assets', count(*) FROM media_assets
  UNION ALL SELECT 'users', count(*) FROM users;
" < /dev/null

echo "Chuyển việc đang Queued/Running trong bản vừa khôi phục thành Canceled, để không chạy lại việc đã làm sau lúc sao lưu..."
docker compose exec -T db psql -U xuong_kenh -d "$RESTORE_DB" -c "
  UPDATE jobs SET status = 'Canceled' WHERE status IN ('Queued', 'Running');
" < /dev/null

echo "Chuyển lần đăng YouTube/TikTok đang dở trong bản vừa khôi phục thành Failed, để không tự đăng tiếp (tệp hay phiên tải lên có thể đã mất) và nhắc kiểm tra lại bên YouTube Studio..."
docker compose exec -T db psql -U xuong_kenh -d "$RESTORE_DB" -c "
  UPDATE publications SET status = 'Failed', error = 'Khôi phục từ bản sao lưu, xem YouTube Studio trước khi đăng lại'
  WHERE status IN ('Queued', 'Uploading', 'Processing');
" < /dev/null

trap - ERR
echo
read -r -p "Bạn xem số liệu ở trên, đúng ý thì gõ y để đổi tên database đang dùng (xuong_kenh) sang bản này. Gõ cái khác để hủy: " CONFIRM
if [ "$CONFIRM" != "y" ] && [ "$CONFIRM" != "Y" ]; then
  echo "Đã hủy, database đang dùng không đổi. Bản vừa khôi phục vẫn còn tên \"$RESTORE_DB\" nếu bạn muốn tự xem lại."
  echo "Khởi động lại api, worker..."
  docker compose start api worker
  exit 0
fi

OLD_NAME="xuong_kenh_cu_$(date +%Y%m%d-%H%M%S)"
echo "Đổi tên database đang dùng thành \"$OLD_NAME\" (không xóa)..."
docker compose exec -T db psql -U xuong_kenh -d postgres -c "ALTER DATABASE xuong_kenh RENAME TO \"$OLD_NAME\";" < /dev/null
echo "Đổi tên bản vừa khôi phục thành \"xuong_kenh\"..."
docker compose exec -T db psql -U xuong_kenh -d postgres -c "ALTER DATABASE \"$RESTORE_DB\" RENAME TO xuong_kenh;" < /dev/null

echo "Khởi động lại api, worker..."
docker compose start api worker

echo "Xong. Database cũ vẫn còn, tên \"$OLD_NAME\" (không tự xóa, bạn tự dọn khi chắc chắn không cần nữa)."

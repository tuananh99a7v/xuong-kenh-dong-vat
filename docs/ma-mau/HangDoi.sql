-- Các câu lệnh của hàng đợi, đã chạy thử với 8 tiến trình cùng lấy việc trên PostgreSQL 16.

-- 1. Lấy một việc. Nhiều worker chạy cùng lúc không bao giờ lấy trùng.
--    Việc đang chạy mà quá hạn khóa nghĩa là worker đã chết, nên lấy lại được.
--    @types là danh sách loại việc worker này biết làm.
UPDATE jobs SET
    status = 'Running', attempts = attempts + 1, locked_by = @worker,
    locked_until = now() + interval '2 minutes', started_at = coalesce(started_at, now())
WHERE id = (
    SELECT id FROM jobs
    WHERE type = ANY (@types)
      AND (status = 'Queued' AND run_at <= now() OR status = 'Running' AND locked_until < now())
      AND attempts < max_attempts AND NOT cancel_requested
    ORDER BY priority DESC, run_at
    FOR UPDATE SKIP LOCKED
    LIMIT 1)
RETURNING *;

-- 2. Nhịp tim, 20 giây một lần, kèm tiến độ. Trả về cancel_requested để worker biết mà dừng.
--    Không trả về dòng nào nghĩa là việc đã bị worker khác lấy: dừng ngay, bỏ kết quả.
UPDATE jobs SET locked_until = now() + interval '2 minutes', progress = @progress, message = @message
WHERE id = @id AND locked_by = @worker AND status = 'Running'
RETURNING cancel_requested;

-- 3. Xong.
UPDATE jobs SET status = 'Done', progress = 100, result = @result, finished_at = now(), locked_by = NULL, locked_until = NULL
WHERE id = @id AND locked_by = @worker AND status = 'Running';

-- 4. Lỗi. Lỗi tạm thời thì xếp lại, chờ lâu dần (30 giây, 2 phút, 8 phút); lỗi hẳn hoặc hết lượt thì dừng.
UPDATE jobs SET
    status = CASE WHEN @retry AND attempts < max_attempts THEN 'Queued' ELSE 'Failed' END,
    run_at = now() + interval '30 seconds' * power(4, attempts - 1),
    finished_at = CASE WHEN @retry AND attempts < max_attempts THEN NULL ELSE now() END,
    error = @error, locked_by = NULL, locked_until = NULL
WHERE id = @id AND locked_by = @worker AND status = 'Running';

-- 5. Dọn việc mà worker chết ở lượt cuối hoặc chết sau khi bạn bấm Hủy, chạy mỗi phút.
UPDATE jobs SET
    status = CASE WHEN cancel_requested THEN 'Canceled' ELSE 'Failed' END,
    error = CASE WHEN cancel_requested THEN '' ELSE 'Máy dừng giữa chừng quá nhiều lần' END,
    finished_at = now(), locked_by = NULL, locked_until = NULL
WHERE status = 'Running' AND locked_until < now() AND (attempts >= max_attempts OR cancel_requested)
RETURNING *;

-- 6. Bấm Hủy. Việc còn chờ thì hủy ngay, việc đang chạy thì đánh dấu để worker tự dừng.
UPDATE jobs SET
    cancel_requested = true,
    status = CASE WHEN status = 'Queued' THEN 'Canceled' ELSE status END,
    finished_at = CASE WHEN status = 'Queued' THEN now() ELSE finished_at END
WHERE id = @id AND status IN ('Queued', 'Running')
RETURNING *;

-- 7. Worker đã dừng theo lệnh Hủy.
UPDATE jobs SET status = 'Canceled', finished_at = now(), locked_by = NULL, locked_until = NULL
WHERE id = @id AND locked_by = @worker AND status = 'Running';

-- 8. Bấm Chạy lại. Đã có việc cùng dedupe_key đang chờ thì ux_jobs_dedupe báo lỗi 23505: trả 409.
UPDATE jobs SET
    status = 'Queued', attempts = 0, cancel_requested = false, progress = 0, message = '', error = '',
    run_at = now(), started_at = NULL, finished_at = NULL
WHERE id = @id AND status IN ('Failed', 'Canceled')
RETURNING *;

-- 9. Ứng dụng tắt bình thường: trả việc lại, không tính lượt này.
UPDATE jobs SET status = 'Queued', attempts = attempts - 1, run_at = now(), locked_by = NULL, locked_until = NULL
WHERE id = @id AND locked_by = @worker AND status = 'Running';

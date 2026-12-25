import { Platform, VideoStage } from './models';

export const GROUPS: Record<string, string> = {
  'viet-nam': 'Việt Nam',
  bien: 'Biển và nước',
  thu: 'Thú',
  chim: 'Chim',
  'con-trung': 'Côn trùng, loài nhỏ',
  'bo-sat-luong-cu': 'Bò sát, lưỡng cư',
};

export const FORMATS: Record<string, string> = {
  'su-that': 'Sự thật lạ',
  'hieu-lam': 'Hiểu lầm',
  'hanh-vi': 'Hành vi',
  'so-sanh': 'So sánh',
  'bao-ton': 'Bảo tồn',
};

export const PLATFORMS: Record<Platform, string> = { youTube: 'YouTube Shorts', tikTok: 'TikTok' };

export const STAGES: { id: VideoStage; name: string; todo: string }[] = [
  { id: 'idea', name: 'Ý tưởng', todo: 'Mở ra và viết kịch bản' },
  { id: 'writing', name: 'Viết', todo: 'Đọc lại kịch bản, thêm ý của bạn' },
  { id: 'production', name: 'Quay, dựng', todo: 'Tìm cảnh, thu giọng, dựng' },
  { id: 'ready', name: 'Sẵn sàng', todo: 'Đăng theo lịch' },
  { id: 'posted', name: 'Đã đăng', todo: 'Ghi số liệu sau vài ngày' },
];

export const stageIndex = (stage: VideoStage) => STAGES.findIndex((x) => x.id === stage);

export const LICENSES = [
  'Pexels',
  'Pixabay',
  'Mixkit',
  'Coverr',
  'CC BY',
  'CC BY-SA',
  'Phạm vi công cộng',
  'Tự quay, tự vẽ',
  'Cảnh AI',
  'Khác',
];

export const CHECKS: { id: string; text: string }[] = [
  { id: 'loai', text: 'Cảnh nào cũng đúng loài đang nói, không lẫn loài họ hàng' },
  { id: 'sai', text: 'Đã đọc lại phần "Dễ nói sai" và lời đọc không vượt quá nguồn' },
  { id: 'nguon', text: 'Mỗi cảnh đi mượn đều có trong sổ nguồn cảnh' },
  { id: 'rieng', text: 'Có giọng hoặc ý riêng của bạn, không chỉ ghép cảnh' },
  { id: 'ai', text: 'Cảnh AI trông như thật đã bật nhãn AI khi đăng' },
  { id: 'thu', text: 'Không có cảnh cù, ôm, cho ăn hay nuôi nhốt thú hoang làm trò vui' },
  { id: 'tat', text: 'Tắt tiếng vẫn hiểu nhờ chữ trên màn hình' },
];

/** Kiểu câu mở đầu, chọn ở màn Kịch bản (prompt 19). */
export const HOOK_TYPES: { id: string; name: string }[] = [
  { id: 'cau-hoi', name: 'Câu hỏi' },
  { id: 'su-that-nguoc', name: 'Sự thật ngược' },
  { id: 'con-so', name: 'Con số' },
  { id: 'canh-la', name: 'Cảnh lạ' },
  { id: 'loi-ke', name: 'Lời kể' },
];

/** Khóa "weekday" của bản so là DayOfWeek của .NET dạng chuỗi số (Chủ nhật=0 ... Thứ Bảy=6). */
export const WEEKDAYS: Record<string, string> = {
  '0': 'Chủ nhật',
  '1': 'Thứ Hai',
  '2': 'Thứ Ba',
  '3': 'Thứ Tư',
  '4': 'Thứ Năm',
  '5': 'Thứ Sáu',
  '6': 'Thứ Bảy',
};

export const LENGTH_BUCKETS: Record<string, string> = {
  'duoi-30': 'Dưới 30 giây',
  '30-45': '30 đến 45 giây',
  'tren-45': 'Trên 45 giây',
};

const HOOK_TYPE_NAMES = Object.fromEntries(HOOK_TYPES.map((h) => [h.id, h.name]));
export const REPORT_DIMENSION_NAMES: Record<string, { title: string; names: Record<string, string> }> = {
  group: { title: 'Nhóm động vật', names: GROUPS },
  format: { title: 'Kiểu nội dung', names: FORMATS },
  hookType: { title: 'Kiểu mở đầu', names: { ...HOOK_TYPE_NAMES, 'chua-chon': 'Chưa chọn' } },
  length: { title: 'Độ dài', names: LENGTH_BUCKETS },
  weekday: { title: 'Thứ đăng', names: WEEKDAYS },
};

const q = encodeURIComponent;
export const FOOTAGE_SITES: { name: string; url: (keyword: string) => string }[] = [
  { name: 'Pexels', url: (k) => `https://www.pexels.com/search/videos/${q(k)}/` },
  { name: 'Pixabay', url: (k) => `https://pixabay.com/videos/search/${q(k)}/` },
  {
    name: 'Wikimedia',
    url: (k) =>
      `https://commons.wikimedia.org/w/index.php?title=Special:MediaSearch&type=video&search=${q(k)}`,
  },
  {
    name: 'Ảnh Wiki',
    url: (k) =>
      `https://commons.wikimedia.org/w/index.php?title=Special:MediaSearch&type=image&search=${q(k)}`,
  },
];

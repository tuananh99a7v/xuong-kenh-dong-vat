import { FootageCredit, Scene, Video } from './models';

/** Đếm số tiếng đọc ra. Mỗi chữ số trong một con số tính là một tiếng. */
export function countSyllables(text: string): number {
  return text
    .split(/\s+/)
    .filter(Boolean)
    .reduce((sum, word) => {
      const digits = word.replace(/\D/g, '').length;
      return sum + (digits || (/\p{L}/u.test(word) ? 1 : 0));
    }, 0);
}

export const readingSeconds = (text: string, pace: number) =>
  Math.round(countSyllables(text) / pace);

export const narrationOf = (scenes: Scene[]) =>
  scenes
    .map((x) => x.narration)
    .filter(Boolean)
    .join('\n\n');

export const onScreenTextOf = (scenes: Scene[]) =>
  scenes
    .map((x) => x.onScreenText)
    .filter(Boolean)
    .join('\n');

// CC BY và CC BY-SA bắt buộc ghi công; Pexels và Pixabay không bắt buộc nên chỉ ghi khi có tên tác giả.
const creditLine = (c: FootageCredit) =>
  c.license === 'Tự quay, tự vẽ' || ((c.license === 'Pexels' || c.license === 'Pixabay') && !c.author)
    ? ''
    : [c.author, c.license, c.license.startsWith('CC') ? 'đã cắt và chỉnh' : '', c.link]
        .filter(Boolean)
        .join(', ');

/** Sổ nguồn cảnh nhập tay gộp với phần tự thêm từ clip đang dùng, bỏ dòng trùng link. */
export function allCredits(video: Video): FootageCredit[] {
  const seen = new Set<string>();
  const merged: FootageCredit[] = [];
  for (const c of [...video.credits, ...video.clipCredits]) {
    if (!c.link || seen.has(c.link)) continue;
    seen.add(c.link);
    merged.push(c);
  }
  return merged;
}

/** Mô tả để đăng, kèm thẻ và phần ghi công nguồn cảnh. */
export function captionOf(video: Video): string {
  const credits = allCredits(video).map(creditLine).filter(Boolean);
  return [video.caption, video.tags, credits.length ? 'Nguồn cảnh:\n' + credits.join('\n') : '']
    .filter(Boolean)
    .join('\n\n');
}

export const fullScriptOf = (video: Video) =>
  [
    video.title,
    ...video.scenes.map(
      (s, n) =>
        `Cảnh ${n + 1}\nLời đọc: ${s.narration}\nChữ: ${s.onScreenText}\nCảnh quay: ${s.footage}`,
    ),
    captionOf(video),
  ].join('\n\n');

export function creditWarning(c: FootageCredit): string {
  if (c.license.startsWith('CC') && (!c.author || !c.link))
    return 'Giấy phép CC bắt buộc ghi tác giả và link, bạn điền thêm nhé.';
  if (c.license === 'Cảnh AI') return 'Cảnh AI trông như thật cần bật nhãn AI khi đăng.';
  if (c.license === 'Khác') return 'Xem lại điều khoản của trang trước khi dùng.';
  return '';
}

/** Bỏ dấu và viết thường để tìm "ca heo" ra "Cá heo". */
export const fold = (text: string) =>
  text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd');

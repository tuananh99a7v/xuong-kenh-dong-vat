import { Video } from './models';
import { allCredits, captionOf, countSyllables, creditWarning, fold, readingSeconds } from './script-text';

describe('script-text', () => {
  it('đếm tiếng, mỗi chữ số tính một tiếng', () => {
    expect(countSyllables('Bay 13.560 km, hết 11 ngày!')).toBe(1 + 5 + 1 + 1 + 2 + 1);
    expect(countSyllables('  - 🐙 ')).toBe(0);
    expect(readingSeconds('một hai ba bốn năm sáu bảy', 3.5)).toBe(2);
  });

  it('bỏ dấu để tìm kiếm', () => {
    expect(fold('Cá heo Đà Nẵng')).toBe('ca heo da nang');
  });

  it('mô tả có phần ghi công, bỏ cảnh tự quay', () => {
    const video = {
      caption: 'Mô tả',
      tags: '#dongvat',
      credits: [
        { link: 'https://a.example', author: 'An', license: 'CC BY' },
        { link: '', author: 'Tôi', license: 'Tự quay, tự vẽ' },
      ],
      clipCredits: [],
    } as unknown as Video;
    expect(captionOf(video)).toBe(
      'Mô tả\n\n#dongvat\n\nNguồn cảnh:\nAn, CC BY, đã cắt và chỉnh, https://a.example',
    );
  });

  it('gộp nguồn nhập tay với clip đang dùng, bỏ dòng trùng link', () => {
    const video = {
      credits: [{ link: 'https://a.example', author: 'An', license: 'CC BY' }],
      clipCredits: [
        { link: 'https://a.example', author: 'Khác tên nhưng trùng link', license: 'CC BY' },
        { link: 'https://b.example', author: 'Bình', license: 'CC BY' },
      ],
    } as unknown as Video;
    expect(allCredits(video).map((c) => c.link)).toEqual(['https://a.example', 'https://b.example']);
  });

  it('nhắc khi giấy phép CC thiếu tác giả hoặc link', () => {
    expect(creditWarning({ link: '', author: 'An', license: 'CC BY-SA' })).toContain('bắt buộc');
    expect(creditWarning({ link: 'x', author: 'An', license: 'CC BY-SA' })).toBe('');
    expect(creditWarning({ link: '', author: '', license: 'Pexels' })).toBe('');
  });

  it('Pexels và Pixabay chỉ ghi công khi có tên tác giả, CC BY-SA luôn ghi dù thiếu tác giả', () => {
    const video = {
      caption: 'Mô tả',
      tags: '#dongvat',
      credits: [
        { link: 'https://p.example', author: '', license: 'Pexels' },
        { link: 'https://q.example', author: 'Chi', license: 'Pixabay' },
        { link: 'https://r.example', author: '', license: 'CC BY-SA' },
      ],
      clipCredits: [],
    } as unknown as Video;
    const caption = captionOf(video);
    expect(caption).not.toContain('p.example');
    expect(caption).toContain('Chi, Pixabay, https://q.example');
    expect(caption).toContain('CC BY-SA, đã cắt và chỉnh, https://r.example');
  });
});

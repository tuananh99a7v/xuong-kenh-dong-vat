import { Component } from '@angular/core';

/** Điều khoản đọc ngày 24/12/2026. */
const LIBRARIES = [
  {
    name: 'Pexels',
    url: 'https://www.pexels.com/license/',
    allowed: 'Ảnh và video miễn phí, sửa được, không bắt buộc ghi công.',
    limits: 'Không bán lại bản gốc, không đưa lên kho ảnh khác.',
  },
  {
    name: 'Pixabay',
    url: 'https://pixabay.com/service/license-summary/',
    allowed: 'Miễn phí, sửa được, không bắt buộc ghi công.',
    limits:
      'Không phát lại nguyên cảnh, không dùng gây hiểu lầm. Cảnh có nhãn AI nằm lẫn trong kết quả.',
  },
  {
    name: 'Mixkit',
    url: 'https://mixkit.co/license/modal/videoFree/',
    allowed: 'Ghi rõ cho dùng trên YouTube và mạng xã hội, không bắt buộc ghi công.',
    limits: 'Kiểm tra giấy phép ở trang của từng cảnh.',
  },
  {
    name: 'Coverr',
    url: 'https://coverr.co/license',
    allowed: 'Miễn phí cả khi kiếm tiền, không bắt buộc ghi công.',
    limits: 'Có cảnh gắn nhãn AI. Không đăng ký Content ID cho cảnh này.',
  },
  {
    name: 'Công viên Yosemite (NPS)',
    url: 'https://www.nps.gov/yose/learn/photosmultimedia/b-roll.htm',
    allowed: 'Cảnh trên trang này thuộc phạm vi công cộng, dùng cho mọi mục đích.',
    limits: 'Chỉ có thiên nhiên và thú Bắc Mỹ. Trang khác của NPS thì đọc lại điều khoản.',
  },
  {
    name: 'NOAA Ocean Exploration',
    url: 'https://oceanexplorer.noaa.gov/backmatter/faqs.html',
    allowed: 'Phần lớn thuộc phạm vi công cộng, hợp với biển sâu.',
    limits: 'Ghi công theo dòng đi kèm. Vài ảnh có bản quyền riêng.',
  },
  {
    name: 'Cục Cá và Động vật hoang dã Mỹ',
    url: 'https://www.fws.gov/library/collections/b-roll-videos',
    allowed: 'Mời tải về dùng, xin ghi công USFWS.',
    limits: 'Vài video có nhạc bản quyền, nên bỏ tiếng gốc.',
  },
  {
    name: 'Wikimedia Commons',
    url: 'https://creativecommons.org/licenses/by-sa/4.0/',
    allowed: 'Có nhiều loài hiếm mà kho khác không có.',
    limits:
      'Mỗi tệp một giấy phép. CC BY và CC BY-SA phải ghi tác giả, link, giấy phép và nói rõ bạn đã sửa. CC BY-SA còn buộc bản dựng dùng lại giấy phép đó.',
  },
];

@Component({
  selector: 'app-settings',
  templateUrl: './settings.html',
})
export class Settings {
  protected readonly libraries = LIBRARIES;
}

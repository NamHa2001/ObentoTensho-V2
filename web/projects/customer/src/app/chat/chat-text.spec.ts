import { isAllowedPath, parseReply } from './chat-text';

describe('Chữ câu trả lời của trợ lý', () => {
  it('chỉ nhận đường dẫn trang khách, giống bộ lọc ở máy chủ', () => {
    expect(isAllowedPath('/menu')).toBe(true);
    expect(isAllowedPath('/menu/com-ga')).toBe(true);
    expect(isAllowedPath('/menu?danhMuc=com-hop')).toBe(true);
    expect(isAllowedPath('/tai-khoan/diem-thuong')).toBe(true);
    expect(isAllowedPath('/tin-tuc/khong-gian-moi')).toBe(true);
    expect(isAllowedPath('/menus')).toBe(false);
    expect(isAllowedPath('/admin')).toBe(false);
    expect(isAllowedPath('/tai-khoan/don-hang')).toBe(false);
    expect(isAllowedPath('//evil.example/menu')).toBe(false);
  });

  it('đường dẫn trong câu đổi thành tên trang và thành nút', () => {
    const r = parseReply('Bạn đặt bàn ở trang /dat-ban, hoặc xem /menu/com-ga-teriyaki.');
    expect(r.text).toBe('Bạn đặt bàn ở trang Đặt bàn, hoặc xem Xem món.');
    expect(r.links).toEqual([
      { path: '/dat-ban', label: 'Đặt bàn' },
      { path: '/menu/com-ga-teriyaki', label: 'Xem món' },
    ]);
  });

  it('link markdown tới trang quán giữ chữ, link lạ chỉ còn chữ, không thành nút', () => {
    const r = parseReply('[Xem thực đơn](/menu) hoặc [bấm đây](/admin) hoặc [x](javascript:alert(1))');
    expect(r.text).toBe('Xem thực đơn hoặc bấm đây hoặc x');
    expect(r.links).toEqual([{ path: '/menu', label: 'Xem thực đơn' }]);
  });

  it('bài tin tức thành nút Xem bài', () => {
    expect(parseReply('Đọc thêm ở /tin-tuc/khong-gian-moi nhé').links).toEqual([{ path: '/tin-tuc/khong-gian-moi', label: 'Xem bài' }]);
  });

  it('ngày tháng và phép chia không bị coi là đường dẫn; nút không lặp', () => {
    const r = parseReply('Mã dùng tới 10/12, giảm 1/2 giá. Xem /khuyen-mai và /khuyen-mai nhé');
    expect(r.text).toBe('Mã dùng tới 10/12, giảm 1/2 giá. Xem Khuyến mãi và Khuyến mãi nhé');
    expect(r.links).toEqual([{ path: '/khuyen-mai', label: 'Khuyến mãi' }]);
  });

  it('link mạng xã hội máy chủ đã giữ thì thành nút mở tab mới', () => {
    const r = parseReply('Theo dõi https://www.facebook.com/obentotensho nhé.');
    expect(r.links).toEqual([{ path: 'https://www.facebook.com/obentotensho', label: 'Facebook', external: true }]);
  });

  it('số điện thoại không bị ngắt dòng giữa số', () => {
    expect(parseReply('Gọi 028 3822 1234 nhé, mở 10:30 đến 21:00').text).toBe('Gọi 028\u00a03822\u00a01234 nhé, mở 10:30 đến 21:00');
  });

  it('thẻ HTML giữ nguyên là chữ (hiện bằng nội suy, không chạy)', () => {
    expect(parseReply('<img src=x onerror=alert(1)>').text).toBe('<img src=x onerror=alert(1)>');
  });
});

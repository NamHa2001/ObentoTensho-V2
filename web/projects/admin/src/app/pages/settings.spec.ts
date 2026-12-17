import { localeNotReadyText, toggleListValue } from './settings';

describe('Ô cài đặt chọn nhiều giá trị', () => {
  const langs = ['vi', 'en', 'ja'];

  it('bật thêm giá trị, giữ thứ tự của danh sách', () => {
    expect(toggleListValue('vi', langs, 'ja', 'vi')).toBe('vi,ja');
    expect(toggleListValue('vi,ja', langs, 'en', 'vi')).toBe('vi,en,ja');
  });

  it('tắt giá trị đang bật', () => {
    expect(toggleListValue('vi,en,ja', langs, 'en', 'vi')).toBe('vi,ja');
  });

  it('giá trị luôn bật không tắt được và tự thêm nếu đang thiếu', () => {
    expect(toggleListValue('vi,en', langs, 'vi', 'vi')).toBe('vi,en');
    expect(toggleListValue('en', langs, 'ja', 'vi')).toBe('vi,en,ja');
  });

  it('bỏ khoảng trắng và giá trị lạ', () => {
    expect(toggleListValue(' vi , xx ', langs, 'en')).toBe('vi,en');
  });
});

describe('Báo lỗi bật ngôn ngữ chưa dịch đủ', () => {
  it('đếm mục còn thiếu theo ngôn ngữ và loại', () => {
    const text = localeNotReadyText(['en:menu_item:1', 'en:menu_item:2', 'en:static_page:gioi-thieu', 'ja:menu_category:3']);
    expect(text).toContain('English: 2 món, 1 trang tĩnh');
    expect(text).toContain('日本語: 1 danh mục');
    expect(text).toContain('trang Bản dịch');
  });
});

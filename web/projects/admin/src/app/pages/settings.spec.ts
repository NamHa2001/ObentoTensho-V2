import { toggleListValue } from './settings';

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

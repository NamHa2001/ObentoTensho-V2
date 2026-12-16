import { currentInAppPath, enabledLangs, formatList, formatVnd, LANG, langOf, langPath, readLangCookie } from './locale';

describe('Ngôn ngữ của bản build', () => {
  it('bản test không dịch nên là tiếng Việt', () => {
    expect(LANG).toBe('vi');
  });

  it('mã lạ hoặc thiếu đều về tiếng Việt', () => {
    expect(langOf('en-GB')).toBe('en');
    expect(langOf('ja')).toBe('ja');
    expect(langOf('fr')).toBe('vi');
    expect(langOf(undefined)).toBe('vi');
  });
});

describe('Đường dẫn sang bản ngôn ngữ khác', () => {
  it('giữ nguyên trang đang xem và tham số', () => {
    expect(langPath('en', '/menu/com-ga?x=1')).toBe('/en/menu/com-ga?x=1');
    expect(langPath('ja', '/')).toBe('/ja/');
    expect(langPath('vi', '/menu')).toBe('/menu');
  });

  it('lấy trang đang mở từ thanh địa chỉ, giữ cả ?… và #… (mã trong liên kết email nằm sau #)', () => {
    const at = (pathname: string, search = '', hash = '') => ({ pathname, search, hash }) as Location;
    expect(currentInAppPath(at('/auth/reset-password', '', '#token=abc'))).toBe('/auth/reset-password#token=abc');
    expect(currentInAppPath(at('/menu', '?danhMuc=com-hop'))).toBe('/menu?danhMuc=com-hop');
    expect(currentInAppPath(at(''))).toBe('/');
  });
});

describe('Ngôn ngữ đang bật', () => {
  it('luôn có tiếng Việt, bỏ mã lạ, giữ thứ tự VI · EN · 日本語', () => {
    expect(enabledLangs('ja,en')).toEqual(['vi', 'en', 'ja']);
    expect(enabledLangs('vi')).toEqual(['vi']);
    expect(enabledLangs('fr, en ')).toEqual(['vi', 'en']);
    expect(enabledLangs(undefined)).toEqual(['vi']);
  });
});

describe('Cookie ngôn ngữ', () => {
  it('chỉ nhận ot-lang có giá trị hợp lệ', () => {
    expect(readLangCookie('a=1; ot-lang=ja; b=2')).toBe('ja');
    expect(readLangCookie('ot-lang=xx')).toBeNull();
    expect(readLangCookie('not-ot-lang=en')).toBeNull();
    expect(readLangCookie('')).toBeNull();
  });
});

describe('Định dạng theo ngôn ngữ (bản tiếng Việt)', () => {
  it('tiền giữ kiểu 150.000 ₫, liệt kê ngăn bằng dấu phẩy', () => {
    expect(formatVnd(150000)).toBe('150.000 ₫');
    expect(formatList(['Trứng', 'Sữa'])).toBe('Trứng, Sữa');
  });
});

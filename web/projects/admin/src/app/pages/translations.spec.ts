import { parseBlocking, translationBody } from './translations';

describe('parseBlocking', () => {
  it('đổi mục chặn sang loại nhập bản dịch và mã', () => {
    expect(parseBlocking('menu_item:12')).toMatchObject({ kind: { value: 'items' }, key: '12' });
    expect(parseBlocking('option_group:3')).toMatchObject({ kind: { value: 'option-groups' }, key: '3' });
    expect(parseBlocking('static_page:about')).toMatchObject({ kind: { value: 'static_page' }, key: 'about' });
  });

  it('bỏ qua mục lạ', () => {
    expect(parseBlocking('unknown:1')).toBeNull();
    expect(parseBlocking('menu_item')).toBeNull();
  });
});

describe('translationBody', () => {
  it('Tên thực đơn bỏ trống gửi chuỗi rỗng để máy chủ báo bắt buộc', () => {
    expect(translationBody(true, { name: '', shortDesc: '' }, false)).toEqual({ name: '', shortDesc: null, fullDescHtml: null, approve: false });
  });

  it('nội dung khác: ô trống gửi null', () => {
    expect(translationBody(false, { title: 'Hello', bodyHtml: '' }, true)).toMatchObject({ title: 'Hello', bodyHtml: null, summary: null, approve: true });
  });
});

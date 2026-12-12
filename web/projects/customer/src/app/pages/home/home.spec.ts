import { excerpt } from './home';

describe('Đoạn trích "Về Tensho" ở trang chủ', () => {
  const story = 'Obento Tensho là quán cơm hộp Nhật nhỏ. Bếp trưởng có hơn 10 năm làm việc tại Nhật. Quán nấu mới mỗi ngày.';

  it('ngắn hơn giới hạn thì giữ nguyên', () => {
    expect(excerpt(story, 200)).toBe(story);
  });

  it('dài hơn giới hạn thì dừng ở cuối câu, không cắt giữa chữ', () => {
    expect(excerpt(story, 90)).toBe('Obento Tensho là quán cơm hộp Nhật nhỏ. Bếp trưởng có hơn 10 năm làm việc tại Nhật.');
  });

  it('câu đầu đã quá dài thì cắt ở ranh giới từ và thêm dấu …', () => {
    expect(excerpt(story, 30)).toBe('Obento Tensho là quán cơm hộp…');
  });
});

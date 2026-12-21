import { Schemas } from '@ot/api';

import { Option, Resource, resource } from './resource';

const SALE: Option[] = [{ value: 'available', label: 'Đang bán' }, { value: 'sold_out', label: 'Hết hàng' }, { value: 'hidden', label: 'Ẩn' }];
const ALLERGENS: Option[] = [
  { value: 'egg', label: 'Trứng' }, { value: 'milk', label: 'Sữa' }, { value: 'soy', label: 'Đậu nành' }, { value: 'wheat', label: 'Lúa mì' }, { value: 'shellfish', label: 'Hải sản có vỏ' },
  { value: 'fish', label: 'Cá' }, { value: 'peanut', label: 'Đậu phộng' }, { value: 'tree_nut', label: 'Các loại hạt' }, { value: 'sesame', label: 'Mè' },
];
const GALLERY: Option[] = [{ value: 'interior', label: 'Trong quán' }, { value: 'exterior', label: 'Bên ngoài' }, { value: 'private', label: 'Phòng riêng' }, { value: 'food', label: 'Món ăn' }, { value: 'event', label: 'Sự kiện' }];
const ROLES: Option[] = [{ value: 'super_admin', label: 'SuperAdmin' }, { value: 'manager', label: 'Quản lý' }, { value: 'reception', label: 'Lễ tân' }, { value: 'kitchen', label: 'Bếp' }, { value: 'cashier', label: 'Thu ngân' }, { value: 'content_editor', label: 'Biên tập' }];
const TIERS: Option[] = [{ value: 'bronze', label: 'Đồng' }, { value: 'silver', label: 'Bạc' }, { value: 'gold', label: 'Vàng' }, { value: 'diamond', label: 'Kim cương' }];
const DAYS: Option[] = [{ value: 1, label: 'Thứ hai' }, { value: 2, label: 'Thứ ba' }, { value: 3, label: 'Thứ tư' }, { value: 4, label: 'Thứ năm' }, { value: 5, label: 'Thứ sáu' }, { value: 6, label: 'Thứ bảy' }, { value: 0, label: 'Chủ nhật' }];
// Mã hành động trong nhật ký (AuditActions ở backend) đổi sang chữ nhân viên đọc được; mã lạ giữ nguyên
const AUDIT_ACTIONS: Record<string, string> = {
  'auth.staff.login_succeeded': 'Đăng nhập', 'auth.staff.login_failed': 'Đăng nhập sai', 'auth.staff.two_factor_enabled': 'Bật xác thực hai bước',
  'auth.staff.two_factor_disabled': 'Tắt xác thực hai bước', 'auth.staff.recovery_codes_regenerated': 'Tạo lại mã khôi phục', 'auth.staff.recovery_code_used': 'Dùng mã khôi phục',
  'auth.staff.password_changed': 'Đổi mật khẩu', 'auth.staff.invite_accepted': 'Nhận lời mời', 'auth.staff.step_up': 'Xác thực lại',
  'auth.refresh_token.reuse_detected': 'Phiên bị hủy do dùng lại mã đăng nhập', 'auth.staff.not_me_reported': 'Báo không phải tôi',
  'chat.conversation.staff_message': 'Chat: nhân viên trả lời khách', 'chat.conversation.ai_disabled': 'Chat: tắt trợ lý AI cho cuộc chat',
  'chat.conversation.ai_enabled': 'Chat: trả lại cho trợ lý AI', 'chat.conversation.callback_done': 'Chat: đã gọi lại khách',
};
// Mã dạng "phân hệ.đối tượng.việc": ghép tên phân hệ và việc, mã chưa biết giữ nguyên
const AUDIT_MODULES: Record<string, string> = {
  auth: 'Đăng nhập, bảo mật', staff: 'Nhân viên', chat: 'Trợ lý chat', reports: 'Báo cáo', customers: 'Khách hàng', invoices: 'Hóa đơn', loyalty: 'Điểm thưởng', media: 'Ảnh', tables: 'Dữ liệu', orders: 'Đơn hàng', reservations: 'Đặt bàn',
  dine_in: 'Gọi món tại bàn', menu: 'Thực đơn', content: 'Nội dung', vouchers: 'Voucher', promotions: 'Khuyến mãi',
};
const AUDIT_VERBS: Record<string, string> = {
  created: 'tạo', updated: 'cập nhật', deleted: 'xóa', status_changed: 'đổi trạng thái', exported: 'xuất', contact_revealed: 'xem liên hệ', viewed: 'xem',
  requested: 'đề nghị', applied: 'áp dụng', rejected: 'từ chối', uploaded: 'tải lên', removed: 'gỡ', changed: 'đổi', issued: 'xuất hóa đơn', cancelled: 'hủy',
  paid: 'thanh toán', refunded: 'hoàn tiền', item_voided: 'hủy món', table_assigned: 'gán bàn', contact_confirmed: 'xác nhận liên hệ', capacity_overridden: 'vượt sức chứa',
  decided: 'duyệt', replied: 'trả lời', restored: 'khôi phục', saved: 'lưu', scheduled: 'hẹn giờ', anonymized: 'ẩn danh hóa', deletion_cancelled: 'hủy yêu cầu xóa',
  regenerate_requested: 'tạo lại ảnh', regenerate_failed: 'tạo lại ảnh lỗi', call_attempt: 'gọi khách', recomputed: 'tính lại',
};
// Khóa là mã đối tượng đúng như backend ghi (lọc gửi nguyên mã); backend lẫn kiểu "Staff" và "menu_item" nên tra nhãn bỏ hoa thường và gạch dưới
const AUDIT_ENTITIES: Record<string, string> = {
  Staff: 'Nhân viên', User: 'Khách', order: 'Đơn hàng', reservation: 'Đặt bàn', menu_item: 'Món', menu_category: 'Danh mục món', option_group: 'Nhóm tùy chọn',
  option: 'Tùy chọn', voucher: 'Voucher', promotion: 'Khuyến mãi', redeem_reward: 'Phần thưởng đổi điểm', loyalty_adjustment: 'Điều chỉnh điểm',
  review: 'Đánh giá', news: 'Tin tức', news_category: 'Chuyên mục tin', banner: 'Banner', gallery_item: 'Ảnh không gian', static_page: 'Trang tĩnh',
  newsletter_campaign: 'Chiến dịch bản tin', image: 'Ảnh', table: 'Bàn', table_area: 'Tầng, khu vực', service_slot: 'Ca phục vụ', blocked_date: 'Ngày khóa',
  opening_hours: 'Giờ mở cửa', special_hours: 'Giờ đặc biệt', invoice_request: 'Yêu cầu hóa đơn', chat_conversation: 'Cuộc chat',
  SystemSetting: 'Cài đặt', DataExport: 'Tệp xuất', Report: 'Báo cáo', daily_stats: 'Số liệu theo ngày', RefreshTokenFamily: 'Phiên đăng nhập',
};
// GUID dài 36 ký tự làm mọi dòng nhật ký xuống 2 hàng. Lấy 8 ký tự cuối (phần ngẫu nhiên): GUID v7 mở đầu bằng thời gian
// nên 8 ký tự đầu trùng nhau với bản ghi tạo cùng phút. Mã không phải GUID giữ nguyên
const shortId = (id: string | null | undefined) => (id && /^[0-9a-f]{8}-[0-9a-f-]{27}$/i.test(id) ? id.slice(-8) : (id ?? ''));
const entityKey = (code: string) => code.replace(/_/g, '').toLowerCase();
const ENTITY_LABELS = new Map(Object.entries(AUDIT_ENTITIES).map(([code, text]) => [entityKey(code), text]));
const entityLabel = (code: string) => ENTITY_LABELS.get(entityKey(code)) ?? code;
const toOptions = (map: Record<string, string>): Option[] => Object.entries(map).map(([value, l]) => ({ value, label: l }));
function auditLabel(action: string): string {
  const parts = action.split('.');
  const module = AUDIT_MODULES[parts[0]];
  const verb = AUDIT_VERBS[parts.at(-1) ?? ''];
  return AUDIT_ACTIONS[action] ?? (module && verb ? `${module}: ${verb}` : action);
}
const MEDIA_TYPES: Option[] = [{ value: 'image', label: 'Ảnh' }, { value: 'video', label: 'Video' }];
const LANGUAGES: Option[] = [{ value: 'vi', label: 'Tiếng Việt' }, { value: 'en', label: 'Tiếng Anh' }, { value: 'ja', label: 'Tiếng Nhật' }];
const label = (options: Option[], value: unknown) => options.find((o) => o.value === value)?.label ?? value;
const GAME_STATUS = { flagged: 'Chờ duyệt', accepted: 'Đã tính điểm', rejected: 'Đã loại' } as Record<string, string>;
const approval = { pending: 'Chờ duyệt', approved: 'Đã duyệt', rejected: 'Từ chối' } as Record<string, string>;

const EXPORT_KIND: Record<string, string> = { customers: 'Khách hàng', newsletter_subscribers: 'Người nhận bản tin' };

export const RESOURCES: Record<string, Resource> = {
  categories: resource<Schemas['AdminCategoryDto']>({
    title: 'Danh mục món', path: 'menu/categories', reorder: true, canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'name', label: 'Tên' }, { key: 'slug', label: 'Đường dẫn' }, { key: 'itemCount', label: 'Số món' }, { key: 'isActive', label: 'Hiện' }],
    fields: [{ key: 'name', label: 'Tên', required: true }, { key: 'slug', label: 'Đường dẫn (để trống tự tạo)' }, { key: 'isActive', label: 'Hiện', type: 'bool', default: true }, { key: 'imageId', label: 'Ảnh', type: 'image' }],
  }),
  items: resource<Schemas['AdminMenuItemDto']>({
    title: 'Món ăn', path: 'menu/items', paged: true, canCreate: true, canEdit: true, canDelete: true, detail: true,
    filters: [{ key: 'q', label: 'Tìm món' }, { key: 'categoryId', label: 'Mọi danh mục', optionsFrom: { path: 'menu/categories', value: 'id', label: 'name' } }, { key: 'status', label: 'Trạng thái', options: SALE }],
    tools: [{ label: 'Xuất Excel', kind: 'download', path: 'menu/items/export', file: 'thuc-don.xlsx' }, { label: 'Tải tệp mẫu', kind: 'download', path: 'menu/items/import-template', file: 'mau-thuc-don.xlsx' }, { label: 'Nhập Excel', kind: 'import', path: 'menu/items/import' }],
    columns: [{ key: 'nameVi', label: 'Tên' }, { key: 'price', label: 'Giá', map: (r) => `${new Intl.NumberFormat('vi-VN').format(r.price)} ₫` }, { key: 'status', label: 'Trạng thái', map: (r) => label(SALE, r.status) }],
    actions: [
      { label: 'Ảnh', link: (r) => ['/item-images', r.id], run: undefined as never },
      { label: 'Hết hàng', when: (r) => r.status === 'available', run: (a, r) => a.patch(`menu/items/${r.id}/status`, { status: 'sold_out', soldOutUntilUtc: null }, r.version) },
      { label: 'Mở bán', when: (r) => r.status !== 'available', run: (a, r) => a.patch(`menu/items/${r.id}/status`, { status: 'available', soldOutUntilUtc: null }, r.version) },
    ],
    fields: [
      { key: 'nameVi', label: 'Tên', required: true },
      { key: 'slug', label: 'Đường dẫn (để trống tự tạo)' },
      { key: 'categoryId', label: 'Danh mục', type: 'select', required: true, optionsFrom: { path: 'menu/categories', value: 'id', label: 'name' } },
      { key: 'price', label: 'Giá', type: 'number', required: true },
      { key: 'originalPrice', label: 'Giá gốc', type: 'number' },
      { key: 'shortDesc', label: 'Mô tả ngắn' },
      { key: 'fullDescHtml', label: 'Mô tả', type: 'rich' },
      { key: 'status', label: 'Trạng thái', type: 'select', required: true, options: SALE, default: 'available' },
      { key: 'allowTakeaway', label: 'Cho mang về', type: 'bool', default: true },
      { key: 'isNew', label: 'Món mới', type: 'bool', read: (r) => r.labels?.isNew },
      { key: 'isBestseller', label: 'Bán chạy', type: 'bool', read: (r) => r.labels?.isBestseller },
      { key: 'isFeatured', label: 'Nổi bật', type: 'bool', read: (r) => r.labels?.isFeatured },
      { key: 'isVegetarian', label: 'Món chay', type: 'bool', read: (r) => r.labels?.isVegetarian },
      { key: 'isSpicy', label: 'Cay', type: 'bool', read: (r) => r.labels?.isSpicy },
      { key: 'allergens', label: 'Dị ứng', type: 'multi', options: ALLERGENS },
      { key: 'optionGroupIds', label: 'Nhóm tùy chọn', type: 'multi', optionsFrom: { path: 'menu/option-groups', value: 'id', label: 'name' } },
    ],
    toBody: ({ isNew, isBestseller, isFeatured, isVegetarian, isSpicy, ...rest }) => ({ ...rest, labels: { isNew: !!isNew, isBestseller: !!isBestseller, isFeatured: !!isFeatured, isVegetarian: !!isVegetarian, isSpicy: !!isSpicy } }),
  }),
  banners: resource<Schemas['AdminBannerDto']>({
    title: 'Banner', path: 'banners', reorder: true, canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'image', label: 'Ảnh', thumb: (r) => r.image?.variants?.at(-1)?.url }, { key: 'title', label: 'Tiêu đề' }, { key: 'showFromDate', label: 'Từ ngày' }, { key: 'showToDate', label: 'Đến ngày' }, { key: 'isActive', label: 'Hiện' }],
    fields: [
      { key: 'imageId', label: 'Ảnh máy tính: 1920 × 666 px (tỉ lệ 75:26), chữ và nút vẽ sẵn trong ảnh', type: 'image', required: true, read: (r) => r.image?.id },
      { key: 'imageMobileId', label: 'Ảnh điện thoại: 1080 × 1620 px (tỉ lệ 2:3)', type: 'image', read: (r) => r.imageMobile?.id },
      { key: 'title', label: 'Tên banner (đọc cho người khiếm thị và Google, không hiện ra)', required: true }, { key: 'subtitle', label: 'Ghi chú nội bộ' }, { key: 'ctaText', label: 'Chữ trên nút (không dùng)' }, { key: 'ctaLink', label: 'Bấm vào banner thì mở (vd /khuyen-mai)' },
      { key: 'showFromDate', label: 'Hiện từ ngày', type: 'date' }, { key: 'showToDate', label: 'Hiện đến ngày', type: 'date' }, { key: 'isActive', label: 'Hiện', type: 'bool', default: true },
    ],
  }),
  gallery: resource<Schemas['AdminGalleryItemDto']>({
    title: 'Không gian', path: 'gallery', reorder: true, canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'image', label: 'Ảnh', thumb: (r) => r.image?.variants?.at(-1)?.url }, { key: 'caption', label: 'Chú thích' }, { key: 'mediaType', label: 'Loại', map: (r) => label(MEDIA_TYPES, r.mediaType) }, { key: 'category', label: 'Nhóm', map: (r) => label(GALLERY, r.category) }, { key: 'isActive', label: 'Hiện' }],
    fields: [
      { key: 'mediaType', label: 'Loại', type: 'select', required: true, default: 'image', options: MEDIA_TYPES },
      { key: 'imageId', label: 'Ảnh', type: 'image', read: (r) => r.image?.id }, { key: 'videoUrl', label: 'Địa chỉ video' },
      { key: 'category', label: 'Nhóm', type: 'select', required: true, default: 'interior', options: GALLERY }, { key: 'caption', label: 'Chú thích' }, { key: 'isActive', label: 'Hiện', type: 'bool', default: true },
    ],
  }),
  news: resource<Schemas['AdminNewsListItemDto'] & Partial<Schemas['AdminNewsDto']>>({
    title: 'Tin tức', path: 'news', paged: true, canCreate: true, canEdit: true, canDelete: true, detail: true,
    filters: [{ key: 'q', label: 'Tìm bài' }],
    columns: [{ key: 'title', label: 'Tiêu đề' }, { key: 'status', label: 'Trạng thái' }, { key: 'publishedAtUtc', label: 'Đăng lúc' }],
    fields: [
      { key: 'title', label: 'Tiêu đề', required: true }, { key: 'slug', label: 'Đường dẫn (để trống tự tạo)' }, { key: 'thumbnailImageId', label: 'Ảnh đại diện', type: 'image', read: (r) => r.thumbnail?.id },
      { key: 'summary', label: 'Tóm tắt' }, { key: 'contentHtml', label: 'Nội dung', type: 'rich', required: true },
      { key: 'categoryId', label: 'Danh mục', type: 'select', optionsFrom: { path: 'news/categories', value: 'id', label: 'name' } }, { key: 'authorDisplayName', label: 'Tác giả' },
      { key: 'metaTitle', label: 'Tiêu đề SEO' }, { key: 'metaDescription', label: 'Mô tả SEO' }, { key: 'ogImageId', label: 'Ảnh chia sẻ', type: 'image', read: (r) => r.ogImage?.id },
      { key: 'status', label: 'Trạng thái', type: 'select', required: true, default: 'draft', options: [{ value: 'draft', label: 'Nháp' }, { value: 'published', label: 'Đăng' }, { value: 'hidden', label: 'Ẩn' }] },
      { key: 'publishedAtUtc', label: 'Đăng lúc', type: 'datetime' },
    ],
  }),
  'news-categories': resource<Schemas['NewsCategoryDto']>({
    title: 'Danh mục tin', path: 'news/categories', canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'name', label: 'Tên' }, { key: 'slug', label: 'Đường dẫn' }, { key: 'isActive', label: 'Hiện' }],
    fields: [{ key: 'name', label: 'Tên', required: true }, { key: 'slug', label: 'Đường dẫn' }, { key: 'isActive', label: 'Hiện', type: 'bool', default: true }],
  }),
  pages: resource<Schemas['StaticPageSummaryDto'] & Partial<Schemas['StaticPageDto']>>({
    title: 'Trang tĩnh', path: 'pages', id: 'slug', canEdit: true, detail: true,
    seedRows: [{ slug: 'about', title: 'Giới thiệu' }, { slug: 'contact', title: 'Liên hệ' }, { slug: 'privacy', title: 'Chính sách bảo mật' }, { slug: 'terms', title: 'Điều khoản' }, { slug: 'policy', title: 'Chính sách hủy và hoàn tiền' }],
    columns: [{ key: 'title', label: 'Tiêu đề' }, { key: 'slug', label: 'Đường dẫn' }, { key: 'updatedAtUtc', label: 'Cập nhật' }],
    fields: [{ key: 'title', label: 'Tiêu đề', required: true }, { key: 'contentHtml', label: 'Nội dung', type: 'rich', required: true }],
  }),
  promotions: resource<Schemas['AdminPromotionDto']>({
    title: 'Chương trình khuyến mãi', path: 'promotions', paged: true, canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'title', label: 'Tên' }, { key: 'startDate', label: 'Từ' }, { key: 'endDate', label: 'Đến' }, { key: 'isActive', label: 'Hiện' }],
    fields: [
      { key: 'title', label: 'Tên', required: true }, { key: 'slug', label: 'Đường dẫn' }, { key: 'descriptionHtml', label: 'Mô tả', type: 'rich' },
      { key: 'startDate', label: 'Từ ngày', type: 'date', required: true }, { key: 'endDate', label: 'Đến ngày', type: 'date', required: true }, { key: 'publicTeaser', label: 'Hiện trước khi bắt đầu', type: 'bool' }, { key: 'isActive', label: 'Hiện', type: 'bool', default: true }, { key: 'bannerImageId', label: 'Ảnh', type: 'image' },
    ],
  }),
  vouchers: resource<Schemas['AdminVoucherDto']>({
    title: 'Voucher', path: 'vouchers', paged: true, canCreate: true, canEdit: true, canDelete: true,
    tools: [
      { label: 'Xuất Excel', kind: 'download', path: 'vouchers/export', file: 'voucher.xlsx' },
      {
        label: 'Sinh hàng loạt', kind: 'form', path: 'vouchers/bulk-generate',
        fields: [
          { key: 'prefix', label: 'Tiền tố mã', required: true }, { key: 'quantity', label: 'Số lượng', type: 'number', required: true, default: 10 },
          { key: 'discountType', label: 'Kiểu giảm', type: 'select', required: true, default: 'percent', options: [{ value: 'percent', label: 'Phần trăm' }, { value: 'fixed', label: 'Số tiền' }] },
          { key: 'appliesTo', label: 'Áp dụng cho', type: 'select', required: true, default: 'items', options: [{ value: 'items', label: 'Tiền món' }, { value: 'shipping', label: 'Phí ship' }] },
          { key: 'discountValue', label: 'Giá trị', type: 'number', required: true }, { key: 'maxDiscountAmount', label: 'Giảm tối đa', type: 'number' }, { key: 'minOrderValue', label: 'Đơn tối thiểu', type: 'number', required: true, default: 0 },
          { key: 'startDate', label: 'Từ ngày', type: 'date' }, { key: 'endDate', label: 'Đến ngày', type: 'date' },
        ],
        toBody: ({ prefix, quantity, ...rest }) => ({ prefix, quantity, template: { code: `${prefix}-MAU`, maxUsageTotal: 1, maxUsagePerUser: 1, applicableTier: null, requireLogin: true, isActive: true, promotionId: null, ...rest } }),
      },
    ],
    filters: [{ key: 'q', label: 'Tìm mã' }, { key: 'approvalStatus', label: 'Duyệt', options: Object.entries(approval).map(([value, l]) => ({ value, label: l })) }],
    columns: [{ key: 'code', label: 'Mã' }, { key: 'discountType', label: 'Kiểu', map: (r) => (r.discountType === 'percent' ? 'Phần trăm' : 'Số tiền') + (r.appliesTo === 'shipping' ? ' phí ship' : '') }, { key: 'discountValue', label: 'Giá trị' }, { key: 'usedCount', label: 'Đã dùng' }, { key: 'approvalStatus', label: 'Duyệt', map: (r) => approval[r.approvalStatus] }, { key: 'isActive', label: 'Bật' }],
    actions: [
      { label: 'Duyệt', when: (r) => r.approvalStatus === 'pending', prompt: 'Ghi chú duyệt', run: (a, r, note) => a.post(`vouchers/${r.id}/approve`, { note }, r.version) },
      { label: 'Từ chối', when: (r) => r.approvalStatus === 'pending', prompt: 'Lý do từ chối', run: (a, r, note) => a.post(`vouchers/${r.id}/reject`, { note }, r.version) },
    ],
    fields: [
      { key: 'code', label: 'Mã', required: true }, { key: 'discountType', label: 'Kiểu giảm', type: 'select', required: true, default: 'percent', options: [{ value: 'percent', label: 'Phần trăm' }, { value: 'fixed', label: 'Số tiền' }] },
      { key: 'appliesTo', label: 'Áp dụng cho', type: 'select', required: true, default: 'items', options: [{ value: 'items', label: 'Tiền món' }, { value: 'shipping', label: 'Phí ship' }] },
      { key: 'discountValue', label: 'Giá trị', type: 'number', required: true }, { key: 'maxDiscountAmount', label: 'Giảm tối đa', type: 'number' }, { key: 'minOrderValue', label: 'Đơn tối thiểu', type: 'number', default: 0, required: true },
      { key: 'maxUsageTotal', label: 'Tổng lượt dùng', type: 'number' }, { key: 'maxUsagePerUser', label: 'Lượt mỗi khách', type: 'number', default: 1, required: true }, { key: 'applicableTier', label: 'Hạng áp dụng', type: 'select', options: TIERS },
      { key: 'requireLogin', label: 'Cần đăng nhập', type: 'bool', default: true }, { key: 'startDate', label: 'Từ ngày', type: 'date' }, { key: 'endDate', label: 'Đến ngày', type: 'date' }, { key: 'isActive', label: 'Bật', type: 'bool', default: true },
      { key: 'promotionId', label: 'Thuộc chương trình', type: 'select', optionsFrom: { path: 'promotions', value: 'id', label: 'title' } },
    ],
  }),
  // Khách bấm "Đổi điểm" sẽ thấy đúng danh sách này; voucher đã đổi giữ nguyên điều kiện lúc đổi
  'redeem-rewards': resource<Schemas['AdminRedeemRewardDto']>({
    title: 'Phần thưởng đổi điểm', path: 'redeem-rewards', canCreate: true, canEdit: true, canDelete: true,
    columns: [
      { key: 'name', label: 'Tên' }, { key: 'pointsCost', label: 'Điểm cần' },
      { key: 'discountValue', label: 'Mức giảm', map: (r) => (r.discountType === 'percent' ? `${r.discountValue}%` : `${new Intl.NumberFormat('vi-VN').format(r.discountValue)} ₫`) },
      { key: 'minOrderValue', label: 'Đơn tối thiểu', map: (r) => `${new Intl.NumberFormat('vi-VN').format(r.minOrderValue)} ₫` }, { key: 'validDays', label: 'Hạn dùng (ngày)' }, { key: 'isActive', label: 'Bật' },
    ],
    fields: [
      { key: 'name', label: 'Tên phần thưởng (khách thấy)', required: true }, { key: 'description', label: 'Mô tả ngắn' },
      { key: 'pointsCost', label: 'Số điểm cần', type: 'number', required: true, default: 100 },
      { key: 'discountType', label: 'Kiểu giảm', type: 'select', required: true, default: 'fixed', options: [{ value: 'percent', label: 'Phần trăm' }, { value: 'fixed', label: 'Số tiền' }] },
      { key: 'discountValue', label: 'Giá trị giảm', type: 'number', required: true }, { key: 'maxDiscountAmount', label: 'Giảm tối đa (với phần trăm)', type: 'number' },
      { key: 'minOrderValue', label: 'Đơn tối thiểu', type: 'number', required: true, default: 0 }, { key: 'validDays', label: 'Voucher dùng trong (ngày)', type: 'number', required: true, default: 30 },
      { key: 'isActive', label: 'Bật', type: 'bool', default: true },
    ],
  }),
  reviews: resource<Schemas['AdminReviewDto']>({
    title: 'Đánh giá', path: 'reviews', paged: true,
    filters: [{ key: 'status', label: 'Trạng thái', options: Object.entries(approval).map(([value, l]) => ({ value, label: l })) }],
    columns: [{ key: 'customerName', label: 'Khách' }, { key: 'itemName', label: 'Món' }, { key: 'rating', label: 'Sao' }, { key: 'comment', label: 'Nhận xét' }, { key: 'status', label: 'Trạng thái', map: (r) => approval[r.status] }],
    actions: [
      { label: 'Duyệt', when: (r) => r.status === 'pending', run: (a, r) => a.post(`reviews/${r.id}/approve`, {}, r.version) },
      { label: 'Từ chối', when: (r) => r.status === 'pending', confirm: 'Từ chối đánh giá này?', run: (a, r) => a.post(`reviews/${r.id}/reject`, {}, r.version) },
      { label: 'Trả lời', prompt: 'Nội dung trả lời', run: (a, r, note) => a.post(`reviews/${r.id}/reply`, { content: note }, r.version) },
    ],
  }),
  'contact-messages': resource<Schemas['ContactMessageDto']>({
    title: 'Tin liên hệ', path: 'contact-messages', paged: true,
    columns: [{ key: 'fullName', label: 'Họ tên' }, { key: 'email', label: 'Email' }, { key: 'phoneNumber', label: 'SĐT' }, { key: 'subject', label: 'Tiêu đề' }, { key: 'message', label: 'Nội dung' }, { key: 'isRead', label: 'Đã đọc' }, { key: 'createdAtUtc', label: 'Lúc' }],
    actions: [{ label: 'Đã đọc', when: (r) => !r.isRead, run: (a, r) => a.post(`contact-messages/${r.id}/read`) }, { label: 'Đã trả lời', when: (r) => !r.repliedAtUtc, run: (a, r) => a.post(`contact-messages/${r.id}/replied`) }],
  }),
  subscribers: resource<Schemas['NewsletterSubscriberDto']>({ title: 'Người nhận bản tin', path: 'newsletter/subscribers', paged: true, tools: [{ label: 'Xuất danh sách', kind: 'reason', path: 'newsletter/subscribers/export', message: 'Lý do xuất danh sách' }], columns: [{ key: 'email', label: 'Email' }, { key: 'lang', label: 'Ngôn ngữ', map: (r) => label(LANGUAGES, r.lang) }, { key: 'isActive', label: 'Đang nhận' }, { key: 'subscribedAtUtc', label: 'Đăng ký lúc' }] }),
  campaigns: resource<Schemas['NewsletterCampaignDto']>({
    title: 'Chiến dịch bản tin', path: 'newsletter/campaigns', paged: true, canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'subject', label: 'Tiêu đề' }, { key: 'status', label: 'Trạng thái' }, { key: 'sentCount', label: 'Đã gửi' }, { key: 'recipientCount', label: 'Người nhận' }],
    actions: [{ label: 'Gửi', when: (r) => r.status === 'draft', confirm: 'Gửi chiến dịch này?', run: (a, r) => a.post(`newsletter/campaigns/${r.id}/send`, {}, r.version) }],
    fields: [{ key: 'subject', label: 'Tiêu đề', required: true }, { key: 'contentHtml', label: 'Nội dung', type: 'rich', required: true }, { key: 'scheduledAtUtc', label: 'Hẹn gửi', type: 'datetime' }],
  }),
  'loyalty-adjustments': resource<Schemas['LoyaltyAdjustmentDto']>({
    title: 'Duyệt điều chỉnh điểm', path: 'loyalty/adjustments',
    columns: [{ key: 'userId', label: 'Khách', map: (r) => r.customerName ?? 'Khách đã xóa' }, { key: 'points', label: 'Điểm' }, { key: 'reason', label: 'Lý do' }, { key: 'status', label: 'Trạng thái', map: (r) => approval[r.status] }, { key: 'requestedAtUtc', label: 'Lúc' }],
    actions: [
      { label: 'Duyệt', when: (r) => r.status === 'pending', prompt: 'Ghi chú', run: (a, r, note) => a.post(`loyalty/adjustments/${r.id}/approve`, { note }) },
      { label: 'Từ chối', when: (r) => r.status === 'pending', prompt: 'Lý do', run: (a, r, note) => a.post(`loyalty/adjustments/${r.id}/reject`, { note }) },
    ],
  }),
  // docs/srs/21 BR-GAM-06: ván nộp nhanh hơn thời lượng chơi bị gắn cờ, quán xem rồi cho tính điểm hoặc loại
  'game-sessions': resource<Schemas['AdminGameSessionDto']>({
    title: 'Ván game cần duyệt', path: 'games/sessions', paged: true,
    filters: [{ key: 'status', label: 'Chờ duyệt', options: [{ value: 'accepted', label: 'Đã tính điểm' }, { value: 'rejected', label: 'Đã loại' }] }],
    columns: [
      { key: 'customerName', label: 'Khách', map: (r) => r.customerName ?? 'Khách đã xóa' }, { key: 'nickname', label: 'Biệt danh' }, { key: 'score', label: 'Điểm' },
      { key: 'seconds', label: 'Chơi thật (giây)', map: (r) => (r.seconds === null ? '' : `${r.seconds} / ${(r.ticks ?? 0) / 20}`) }, { key: 'status', label: 'Trạng thái', map: (r) => GAME_STATUS[r.status] ?? r.status }, { key: 'submittedAtUtc', label: 'Lúc nộp', nowrap: true },
    ],
    actions: [
      { label: 'Tính điểm', when: (r) => r.status === 'flagged', confirm: 'Cho ván này lên bảng xếp hạng?', run: (a, r) => a.post(`games/sessions/${r.id}/approve`) },
      { label: 'Loại', when: (r) => r.status === 'flagged', confirm: 'Loại ván này, không tính điểm?', run: (a, r) => a.post(`games/sessions/${r.id}/reject`) },
      { label: 'Xem khách', link: (r) => ['/customers', r.userId], run: undefined as never },
    ],
  }),
  'table-areas': resource<Schemas['TableAreaDto']>({
    title: 'Khu vực', path: 'table-areas', canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'name', label: 'Tên' }, { key: 'isActive', label: 'Hoạt động' }],
    fields: [{ key: 'name', label: 'Tên', required: true }, { key: 'isActive', label: 'Hoạt động', type: 'bool', default: true }],
  }),
  tables: resource<Schemas['TableDto']>({
    title: 'Bàn', path: 'tables', canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'name', label: 'Tên' }, { key: 'minCapacity', label: 'Ít nhất' }, { key: 'maxCapacity', label: 'Nhiều nhất' }, { key: 'status', label: 'Trạng thái' }, { key: 'isActive', label: 'Hoạt động' }],
    fields: [
      { key: 'areaId', label: 'Khu vực', type: 'select', required: true, optionsFrom: { path: 'table-areas', value: 'id', label: 'name' } }, { key: 'name', label: 'Tên', required: true },
      { key: 'minCapacity', label: 'Số khách ít nhất', type: 'number', required: true, default: 1 }, { key: 'maxCapacity', label: 'Số khách nhiều nhất', type: 'number', required: true, default: 4 }, { key: 'isActive', label: 'Hoạt động', type: 'bool', default: true },
    ],
    toBody: (b) => ({ ...b, layout: { x: 0, y: 0, width: 80, height: 80, rotation: 0 } }),
  }),
  'service-slots': resource<Schemas['ServiceSlotDto']>({
    title: 'Ca phục vụ', path: 'service-slots', canCreate: true, canEdit: true, canDelete: true,
    columns: [{ key: 'dayOfWeek', label: 'Thứ', map: (r) => (r.dayOfWeek === null ? 'Mọi ngày' : label(DAYS, r.dayOfWeek)) }, { key: 'start', label: 'Bắt đầu' }, { key: 'end', label: 'Kết thúc' }, { key: 'maxReservations', label: 'Tối đa lượt' }, { key: 'maxGuests', label: 'Tối đa khách' }, { key: 'isActive', label: 'Hoạt động' }],
    fields: [{ key: 'dayOfWeek', label: 'Thứ (trống = mọi ngày)', type: 'select', options: DAYS }, { key: 'start', label: 'Bắt đầu', type: 'time', required: true }, { key: 'end', label: 'Kết thúc', type: 'time', required: true }, { key: 'maxReservations', label: 'Tối đa lượt đặt', type: 'number', required: true, default: 10 }, { key: 'maxGuests', label: 'Tối đa khách', type: 'number' }, { key: 'isActive', label: 'Hoạt động', type: 'bool', default: true }],
  }),
  'blocked-dates': resource<Schemas['BlockedDateDto']>({
    title: 'Ngày khóa', path: 'blocked-dates', canCreate: true, canDelete: true,
    columns: [{ key: 'date', label: 'Ngày' }, { key: 'appliesTo', label: 'Áp dụng' }, { key: 'start', label: 'Từ giờ' }, { key: 'end', label: 'Đến giờ' }, { key: 'reason', label: 'Lý do' }],
    fields: [{ key: 'date', label: 'Ngày', type: 'date', required: true }, { key: 'appliesTo', label: 'Áp dụng', type: 'select', required: true, default: 'both', options: [{ value: 'both', label: 'Cả hai' }, { value: 'reservation', label: 'Đặt bàn' }, { value: 'order', label: 'Đặt món' }] }, { key: 'start', label: 'Từ giờ (trống = cả ngày)', type: 'time' }, { key: 'end', label: 'Đến giờ', type: 'time' }, { key: 'reason', label: 'Lý do' }],
  }),
  staff: resource<Schemas['StaffDto']>({
    title: 'Nhân viên', path: 'staff', paged: true, canCreate: true, canEdit: true,
    filters: [{ key: 'q', label: 'Tìm' }],
    columns: [{ key: 'fullName', label: 'Họ tên' }, { key: 'email', label: 'Email' }, { key: 'role', label: 'Vai trò', map: (r) => label(ROLES, r.role) }, { key: 'isActive', label: 'Hoạt động' }, { key: 'totpEnabled', label: '2FA' }, { key: 'invitePending', label: 'Chờ nhận lời mời' }],
    actions: [
      { label: 'Khóa', when: (r) => r.isActive, confirm: 'Khóa nhân viên này?', run: (a, r) => a.patch(`staff/${r.id}/status`, { isActive: false }) },
      { label: 'Mở khóa', when: (r) => !r.isActive, run: (a, r) => a.patch(`staff/${r.id}/status`, { isActive: true }) },
      { label: 'Mời lại', when: (r) => r.invitePending, run: (a, r) => a.post(`staff/${r.id}/resend-invite`) },
      { label: 'Thu hồi phiên', confirm: 'Đăng xuất nhân viên này khỏi mọi thiết bị?', run: (a, r) => a.post(`staff/${r.id}/revoke-sessions`) },
      { label: 'Đặt lại xác thực hai bước', confirm: 'Đặt lại xác thực hai bước của nhân viên này?', run: (a, r) => a.post(`staff/${r.id}/reset-2fa`) },
    ],
    fields: [{ key: 'fullName', label: 'Họ tên', required: true }, { key: 'email', label: 'Email', type: 'email', required: true, createOnly: true }, { key: 'role', label: 'Vai trò', type: 'select', required: true, default: 'reception', options: ROLES }],
  }),
  audit: resource<Schemas['AuditLogDto']>({
    title: 'Nhật ký thao tác', path: 'audit-logs', paged: true,
    // Lọc theo người làm, khoảng ngày (giờ VN, máy chủ tính trọn ngày), phân hệ và loại đối tượng
    filters: [
      { key: 'actorId', label: 'Mọi người thực hiện', optionsFrom: { path: 'staff', value: 'id', label: 'fullName' } },
      { key: 'from', label: 'Từ ngày', type: 'date' },
      { key: 'to', label: 'Đến ngày', type: 'date' },
      { key: 'action', label: 'Mọi phân hệ', options: toOptions(AUDIT_MODULES) },
      { key: 'entityType', label: 'Mọi đối tượng', options: toOptions(AUDIT_ENTITIES) },
    ],
    columns: [{ key: 'createdAtUtc', label: 'Lúc', nowrap: true }, { key: 'actorName', label: 'Người làm' }, { key: 'action', label: 'Hành động', map: (r) => auditLabel(r.action) }, { key: 'entityType', label: 'Đối tượng', map: (r) => (r.entityType ? entityLabel(r.entityType) : '') }, { key: 'entityId', label: 'Mã', nowrap: true, map: (r) => shortId(r.entityId) }, { key: 'ipAddress', label: 'IP' }],
  }),
  exports: resource<Schemas['DataExportDto']>({ title: 'Tệp xuất', path: 'exports', columns: [{ key: 'kind', label: 'Loại', map: (r) => EXPORT_KIND[r.kind] ?? r.kind }, { key: 'status', label: 'Trạng thái' }, { key: 'rowCount', label: 'Số dòng' }, { key: 'createdAtUtc', label: 'Lúc' }, { key: 'expiresAtUtc', label: 'Hết hạn' }] }),
};

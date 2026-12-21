import { Routes } from '@angular/router';

import { authGuard, guestGuard, verifiedGuard } from './core/auth';

const auth = () => import('./pages/auth/password');
const order = () => import('./pages/order/order-detail');
const content = () => import('./pages/content/content');
const account = () => import('./pages/account/account');
const login = () => import('./pages/auth/login').then((m) => m.Login);
const reset = () => auth().then((m) => m.Reset);
const tokenAction = () => auth().then((m) => m.TokenAction);
const lookup = () => order().then((m) => m.Lookup);
const staticPage = () => content().then((m) => m.StaticPage);
const verifyEmail = { title: $localize`Xác thực email`, endpoint: 'auth/verify-email' };
const page = (name: string) => `${name} | Obento Tensho`;

// data.back: trang cha của nút quay lại trên thanh tiêu đề (điện thoại)
// Các đường dẫn tiếng Anh (/auth, /orders, /reservations, /account) là liên kết trong email đã gửi
export const routes: Routes = [
  { path: '', loadComponent: () => import('./pages/home/home').then((m) => m.Home), title: `Obento Tensho | ${$localize`Cơm hộp Nhật`}` },
  { path: 'menu', loadComponent: () => import('./pages/menu/menu').then((m) => m.Menu), title: page($localize`Thực đơn`) },
  { path: 'menu/:slug', data: { back: '/menu' }, loadComponent: () => import('./pages/menu-detail/menu-detail').then((m) => m.MenuDetail) },
  { path: 'dat-ban', canActivate: [verifiedGuard], loadComponent: () => import('./pages/reservation/reservation').then((m) => m.Reservation), title: page($localize`Đặt bàn`) },
  { path: 'gio-hang', loadComponent: () => import('./pages/order/cart').then((m) => m.CartPage), title: page($localize`Giỏ hàng`) },
  { path: 'thanh-toan', canActivate: [verifiedGuard], data: { back: '/gio-hang' }, loadComponent: () => import('./pages/order/checkout').then((m) => m.Checkout), title: page($localize`Thanh toán`) },
  { path: 'xac-nhan/:code', canActivate: [authGuard], data: { fresh: true }, loadComponent: () => order().then((m) => m.OrderDetail), title: page($localize`Xác nhận đơn`) },
  { path: 'choi-game', loadComponent: () => import('./pages/game/game').then((m) => m.Game), title: page($localize`Mini game`) },
  { path: 'tra-cuu', loadComponent: lookup, title: page($localize`Tra cứu`) },
  { path: 'orders/lookup', loadComponent: lookup, title: page($localize`Tra cứu`) },
  { path: 'reservations/lookup', data: { kind: 'reservation' }, loadComponent: lookup, title: page($localize`Tra cứu`) },
  { path: 'orders/track', loadComponent: () => order().then((m) => m.Track), title: page($localize`Theo dõi đơn`) },
  { path: 'reservations/manage', loadComponent: () => order().then((m) => m.ManageReservation), title: page($localize`Đặt bàn`) },
  { path: 'reservations', redirectTo: 'tai-khoan/dat-ban', pathMatch: 'full' },

  { path: 'gioi-thieu', data: { slug: 'about', heading: $localize`Giới thiệu` }, loadComponent: staticPage, title: page($localize`Giới thiệu`) },
  { path: 'chinh-sach-bao-mat', data: { slug: 'privacy', heading: $localize`Chính sách bảo mật` }, loadComponent: staticPage, title: page($localize`Chính sách bảo mật`) },
  { path: 'dieu-khoan', data: { slug: 'terms', heading: $localize`Điều khoản` }, loadComponent: staticPage, title: page($localize`Điều khoản`) },
  { path: 'chinh-sach-huy-hoan', data: { slug: 'policy', heading: $localize`Chính sách hủy và hoàn tiền` }, loadComponent: staticPage, title: page($localize`Chính sách hủy và hoàn tiền`) },
  { path: 'lien-he', loadComponent: () => content().then((m) => m.Contact), title: page($localize`Liên hệ`) },
  { path: 'khong-gian', loadComponent: () => content().then((m) => m.Gallery), title: page($localize`Không gian`) },
  { path: 'khuyen-mai', loadComponent: () => content().then((m) => m.Promotions), title: page($localize`Khuyến mãi`) },
  { path: 'khuyen-mai/:slug', data: { back: '/khuyen-mai' }, loadComponent: () => content().then((m) => m.Promotion), title: page($localize`Khuyến mãi`) },
  { path: 'tin-tuc', loadComponent: () => content().then((m) => m.NewsList), title: page($localize`Tin tức`) },
  { path: 'tin-tuc/:slug', data: { back: '/tin-tuc' }, loadComponent: () => content().then((m) => m.NewsArticle), title: page($localize`Tin tức`) },

  { path: 'dang-nhap', canActivate: [guestGuard], loadComponent: login, title: page($localize`Đăng nhập`) },
  { path: 'auth/login', canActivate: [guestGuard], loadComponent: login, title: page($localize`Đăng nhập`) },
  { path: 'dang-ky', canActivate: [guestGuard], loadComponent: () => import('./pages/auth/register').then((m) => m.Register), title: page($localize`Đăng ký`) },
  { path: 'quen-mat-khau', loadComponent: () => auth().then((m) => m.Forgot), title: page($localize`Quên mật khẩu`) },
  { path: 'dat-lai-mat-khau', loadComponent: reset, title: page($localize`Đặt lại mật khẩu`) },
  { path: 'auth/reset-password', loadComponent: reset, title: page($localize`Đặt lại mật khẩu`) },
  { path: 'xac-thuc-email', data: verifyEmail, loadComponent: tokenAction, title: page($localize`Xác thực email`) },
  { path: 'auth/verify-email', data: verifyEmail, loadComponent: tokenAction, title: page($localize`Xác thực email`) },
  { path: 'xac-minh-sdt', canActivate: [authGuard], loadComponent: () => import('./pages/auth/phone-verify').then((m) => m.PhoneVerify), title: page($localize`Xác minh số điện thoại`) },
  { path: 'xac-minh-email', canActivate: [authGuard], loadComponent: () => import('./pages/auth/phone-verify').then((m) => m.EmailVerify), title: page($localize`Xác thực email`) },
  { path: 'account/confirm-email', canActivate: [authGuard], data: { title: $localize`Xác nhận đổi email`, endpoint: 'account/confirm-email' }, loadComponent: tokenAction, title: page($localize`Xác nhận đổi email`) },
  { path: 'newsletter/confirm', data: { title: $localize`Xác nhận đăng ký bản tin`, endpoint: 'newsletter/confirm' }, loadComponent: tokenAction, title: page($localize`Bản tin`) },
  { path: 'newsletter/unsubscribe', data: { title: $localize`Hủy nhận bản tin`, endpoint: 'newsletter/unsubscribe' }, loadComponent: tokenAction, title: page($localize`Bản tin`) },
  { path: 'account/points', redirectTo: 'tai-khoan/diem-thuong', pathMatch: 'full' },
  { path: 'account/vouchers', redirectTo: 'tai-khoan/diem-thuong', pathMatch: 'full' },

  { path: 'tai-khoan/don-hang/:code', canActivate: [authGuard], data: { back: '/tai-khoan/don-hang' }, loadComponent: () => order().then((m) => m.OrderDetail), title: page($localize`Chi tiết đơn`) },
  {
    path: 'tai-khoan',
    canActivate: [authGuard],
    loadComponent: () => account().then((m) => m.Account),
    title: page($localize`Tài khoản`),
    children: [
      { path: '', redirectTo: 'tong-quan', pathMatch: 'full' },
      { path: 'tong-quan', title: page($localize`Tổng quan tài khoản`), loadComponent: () => account().then((m) => m.AccountOverview) },
      { path: 'thong-tin', title: page($localize`Thông tin tài khoản`), loadComponent: () => account().then((m) => m.AccountProfile) },
      { path: 'dat-ban', title: page($localize`Đặt bàn của tôi`), loadComponent: () => account().then((m) => m.AccountReservations) },
      { path: 'don-hang', title: page($localize`Đơn hàng của tôi`), loadComponent: () => account().then((m) => m.AccountOrders) },
      { path: 'diem-thuong', title: page($localize`Điểm thưởng và voucher`), loadComponent: () => account().then((m) => m.AccountPoints) },
      { path: 'danh-gia', title: page($localize`Đánh giá của tôi`), loadComponent: () => account().then((m) => m.AccountReviews) },
    ],
  },
  { path: '**', loadComponent: () => content().then((m) => m.NotFound), title: page($localize`Không tìm thấy`) },
];

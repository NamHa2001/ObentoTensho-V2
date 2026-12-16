import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { currentInAppPath, LANG, langPath, readLangCookie } from './app/core/locale';

// BR-I18N-08: khách đã chọn ngôn ngữ khác thì mở thẳng bản đó trước khi dựng trang, không hiện bản này rồi mới nhảy.
// Chưa chọn lần nào thì không tự đoán theo trình duyệt
const chosen = readLangCookie(document.cookie);
if (chosen && chosen !== LANG) {
  location.replace(langPath(chosen, currentInAppPath(location)));
} else {
  bootstrapApplication(App, appConfig)
    .catch((err) => console.error(err));
}

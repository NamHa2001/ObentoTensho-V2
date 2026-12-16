import { DOCUMENT } from '@angular/common';
import { inject, Injectable, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

import { Api } from './api';
import { currentInAppPath, enabledLangs, Lang, LANG, LANGS, langPath, writeLangCookie } from './locale';

// docs/srs/22 BR-I18N-08: bộ chuyển ngôn ngữ chỉ hiện ngôn ngữ chủ quán đã bật (i18n.enabledLocales).
// Ngôn ngữ chưa bật mà khách vẫn mở (link cũ, cookie cũ) thì chuyển về bản tiếng Việt cùng trang.
@Injectable({ providedIn: 'root' })
export class Languages {
  private readonly document = inject(DOCUMENT);
  private readonly router = inject(Router);
  private readonly api = inject(Api);

  readonly enabled = signal<Lang[]>(['vi']);

  // Chỉ gọi ở trình duyệt
  start(): void {
    this.api.getOr<Record<string, string>>('public/settings', {}).subscribe((settings) => {
      const enabled = enabledLangs(settings['i18n.enabledLocales']);
      this.enabled.set(enabled);
      if (!enabled.includes(LANG)) {
        // Ghi lại cookie trước khi chuyển, để bản tiếng Việt không đọc cookie cũ rồi đẩy ngược về đây
        writeLangCookie(this.document, 'vi');
        this.document.location.replace(langPath('vi', currentInAppPath(this.document.location)));
        return;
      }

      this.updateLinks(this.router.url);
    });

    this.router.events
      .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd))
      .subscribe((e) => this.updateLinks(e.urlAfterRedirects));
  }

  switchTo(lang: Lang): void {
    writeLangCookie(this.document, lang);
    if (lang !== LANG) {
      this.document.location.assign(langPath(lang, currentInAppPath(this.document.location)));
    }
  }

  // SEO (docs/srs/22 §4.1): canonical của bản đang xem và hreflang cho mọi ngôn ngữ đang bật
  private updateLinks(url: string): void {
    const head = this.document.head;
    head.querySelectorAll('link[data-ot-lang]').forEach((el) => el.remove());
    const path = url.split(/[?#]/)[0];
    const add = (rel: string, lang: Lang, hreflang?: string) => {
      const link = this.document.createElement('link');
      link.rel = rel;
      link.href = this.document.location.origin + langPath(lang, path);
      if (hreflang) {
        link.hreflang = hreflang;
      }

      link.setAttribute('data-ot-lang', '');
      head.appendChild(link);
    };

    add('canonical', LANG);
    const enabled = this.enabled();
    if (enabled.length > 1) {
      for (const lang of LANGS.filter((l) => enabled.includes(l))) {
        add('alternate', lang, lang);
      }

      add('alternate', 'vi', 'x-default');
    }
  }
}

import { afterNextRender, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';

import { ChatLauncher } from './chat/chat-launcher';
import { Auth } from './core/auth';
import { DialogHost } from './core/dialog';
import { Languages } from './core/lang';
import { BottomNav } from './layout/bottom-nav';
import { PageBackground } from './layout/page-background';
import { SiteFooter } from './layout/site-footer';
import { SiteHeader } from './layout/site-header';

@Component({
  selector: 'ot-root',
  imports: [RouterOutlet, SiteHeader, BottomNav, SiteFooter, DialogHost, PageBackground, ChatLauncher],
  templateUrl: './app.html',
})
export class App {
  private readonly auth = inject(Auth);
  private readonly languages = inject(Languages);

  // Khôi phục phiên đăng nhập sau khi trang đã hiện
  constructor() {
    afterNextRender(() => {
      void this.auth.init();
      this.languages.start();
    });
  }
}

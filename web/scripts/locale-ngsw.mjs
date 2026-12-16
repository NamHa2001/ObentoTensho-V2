// Chạy sau `ng build customer`: sửa ngsw.json của bản /en/ và /ja/.
// ngsw-config.json dùng chung cho mọi ngôn ngữ; bản tiếng Việt ở gốc phải bỏ qua /en/**, /ja/** để không trả trang tiếng Việt
// cho đường dẫn tiếng Anh, nhưng Angular không ghép quy tắc đó với base href, nên bản /en/ cũng tự bỏ qua trang của chính nó
// và mất khả năng mở trang khi mất mạng. Script bỏ đúng quy tắc loại trừ tiền tố của chính ngôn ngữ đó.
// Dùng: node scripts/locale-ngsw.mjs dist/customer/browser
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const LOCALES = ['en', 'ja'];
const dir = process.argv[2];
if (!dir || !existsSync(join(dir, 'ngsw.json'))) {
  console.error(`Không thấy ngsw.json trong "${dir}"`);
  process.exit(1);
}

for (const locale of LOCALES) {
  const file = join(dir, locale, 'ngsw.json');
  if (!existsSync(file)) {
    console.error(`Thiếu ${file}: bản build chưa có ngôn ngữ ${locale}`);
    process.exit(1);
  }

  const ngsw = JSON.parse(readFileSync(file, 'utf8'));
  const own = `^\\/${locale}\\/.*$`;
  const before = ngsw.navigationUrls.length;
  ngsw.navigationUrls = ngsw.navigationUrls.filter((u) => u.positive || u.regex !== own);
  if (ngsw.navigationUrls.length !== before - 1) {
    console.error(`${file}: không tìm thấy đúng một quy tắc loại trừ ${own}`);
    process.exit(1);
  }

  writeFileSync(file, JSON.stringify(ngsw, null, 2));
  console.log(`${file}: trang /${locale}/ được service worker phục vụ khi mất mạng`);
}

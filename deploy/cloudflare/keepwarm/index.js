// Giữ API trên MonsterASP luôn chạy: IIS tắt ứng dụng khi lâu không có request, lần mở trang sau phải chờ khởi động
// vài giây và trang khách trắng trong lúc đó (VIEC_CON_NO R24). Cloudflare gọi /health/live theo lịch trong wrangler.toml.
// Biến API_ORIGIN (vd https://obento-api.runasp.net) truyền khi deploy. Không có địa chỉ công khai (workers_dev = false).
export default {
  async scheduled(_event, env, ctx) {
    ctx.waitUntil(ping(env.API_ORIGIN));
  },
};

async function ping(origin) {
  if (!origin) {
    console.error('Chưa cấu hình API_ORIGIN');
    return;
  }

  const started = Date.now();
  try {
    const response = await fetch(`${origin}/health/live`, { headers: { 'User-Agent': 'obento-keepwarm' } });
    console.log(`health/live ${response.status} sau ${Date.now() - started} ms`);
  } catch (error) {
    console.error(`health/live lỗi sau ${Date.now() - started} ms: ${error}`);
  }
}

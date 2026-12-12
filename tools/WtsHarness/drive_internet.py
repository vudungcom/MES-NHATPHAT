# [INTERNET-USER 2026-12-12] Bấm trang thật: Đăng nhập từ Internet (Cài đặt › Danh sách User + trang Đăng nhập + đăng xuất khi ra Internet).
#   Harness nghe 127.0.0.1 → app tin header X-Forwarded-For (UseForwardedHeaders, KnownProxies = loopback) → giả "người ở Internet" bằng
#   X-Forwarded-For: 8.8.8.8, "trong xưởng" bằng 192.168.x.x / IP xưởng 14.224.175.61 (y như sau Caddy / cloudflared trên máy chủ).
#   I1 công tắc TẮT (mặc định): gc01 từ Internet đăng nhập được (như trước)
#   I2 admin (máy chủ) mở Danh sách User: khung "Chặn đăng nhập từ Internet" Đang TẮT, IP máy 127.0.0.1 → Mạng xưởng, cột "Vào từ Internet"
#   I3 IP thêm sai dạng → báo, không lưu · I4 bật chặn + IP thêm → Đang BẬT
#   I5 gc01 từ Internet: đúng mật khẩu → lời "chỉ đăng nhập được trong mạng nội bộ" (error=5); sai mật khẩu → lời sai mật khẩu như cũ
#   I6 gc01 từ LAN 192.168.1.50 đăng nhập được; cùng phiên chuyển sang Internet → mở trang bị đưa về /login (đăng xuất)
#   I7 kcs01 từ IP xưởng 14.224.175.61 (trong danh sách thêm) đăng nhập được
#   I8 admin tích "Vào từ Internet" cho gc01 → cột "Được phép"; gc01 từ Internet đăng nhập được, mở trang được
#   I9 admin (chưa tích) từ Internet → bị chặn như mọi người
#   I10 TẮT chặn → admin từ Internet vào được; đang ở Internet bật lại chặn khi chính mình chưa tích → từ chối, vẫn TẮT
#   I11 admin tự tích mình → bật được từ Internet; tự bỏ tích mình khi đang ở Internet → từ chối
#   I13 công tắc "Vào từ Internet" bấm thẳng trên bảng: lưu ngay; tự tắt của mình ở Internet → báo, công tắc quay lại
#   I12 trang đang mở ở Internet: Admin bỏ tích → tự về /login trong ~1 phút; người trong LAN mở trang lâu không bị đá
# Chạy: python3 drive_internet.py <port> <nhãn>   (harness dựng bằng mk.sh, khởi động mới tinh — rundrv.sh)
import sys, asyncio
from playwright.async_api import async_playwright
PORT = sys.argv[1]; OUT = sys.argv[2]
BASE = f"http://127.0.0.1:{PORT}"
NET = "8.8.8.8"
fails = 0
def ok(cond, name, info=""):
    global fails
    if not cond: fails += 1
    print(("  ĐẠT  " if cond else "  SAI  ") + name + (("\n         → " + str(info)[:400]) if (not cond and info not in (None, "")) else ""))

async def new_ctx(b, ip=None):
    ctx = await b.new_context(extra_http_headers=({"X-Forwarded-For": ip} if ip else {}))
    ctx.set_default_timeout(15000)
    pg = await ctx.new_page(); await pg.set_viewport_size({"width": 1700, "height": 1100})
    return ctx, pg

async def login(b, user, pw, ip=None):
    ctx, pg = await new_ctx(b, ip)
    await pg.goto(BASE + "/login"); await pg.fill("#username", user); await pg.fill("#password", pw)
    await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
    return ctx, pg

async def users_tab(pg):
    await pg.goto(BASE + "/settings"); await pg.wait_for_timeout(2500)
    await pg.locator("text=Danh sách User").first.click(); await pg.wait_for_timeout(800)
    return await pg.inner_text("body")

async def luu_cai_dat(pg, bat, ip_them):
    sw = pg.locator("#chkChanInternet")
    if (await sw.is_checked()) != bat: await sw.click()
    await pg.locator("input[placeholder='VD: 14.224.175.61, 10.8.0.0/24']").fill(ip_them)
    await pg.wait_for_timeout(200)
    await pg.locator("button:has-text('Lưu cài đặt')").click(); await pg.wait_for_timeout(1500)
    return await pg.inner_text("body")

async def sua_user(pg, username, tich):
    row = pg.locator("tr", has=pg.locator("td", has_text=username)).first
    await row.locator("button[title='Sửa thông tin']").click(); await pg.wait_for_timeout(500)
    chk = pg.locator("#chkInternet")
    if (await chk.is_checked()) != tich: await chk.click()
    await pg.wait_for_timeout(200)
    await pg.locator("button:has-text('Lưu thông tin')").click(); await pg.wait_for_timeout(1500)
    pop = await pg.locator(".mes-modal").inner_text() if await pg.locator(".mes-modal").count() else ""
    return pop, await pg.inner_text("body")

def cell_internet(t, username):
    ls = t.split("\n")   # ô "Vào từ Internet" có công tắc → chữ của ô có thể rơi xuống dòng sau
    for i, l in enumerate(ls):
        if l.startswith(username + "\t"): return l + " " + (ls[i + 1] if i + 1 < len(ls) else "")
    return ""

async def main():
    async with async_playwright() as p:
        b = await p.chromium.launch()
        try:
            ctx, pg = await login(b, "gc01", "123456", NET)
            ok("/login" not in pg.url, "I1 công tắc TẮT (mặc định, chưa có dòng cài đặt): gc01 từ Internet đăng nhập được như trước", pg.url)
            await ctx.close()

            cA, pa = await login(b, "admin", "admin123")
            t = await users_tab(pa)
            ok("Đang TẮT chặn" in t and "127.0.0.1" in t and "Mạng xưởng" in t and "Vào từ Internet" in t and "Chỉ mạng xưởng" in t,
               "I2 admin (máy chủ) mở Danh sách User: Đang TẮT, IP 127.0.0.1 → Mạng xưởng, cột \"Vào từ Internet\" = Chỉ mạng xưởng",
               [l for l in t.split("\n") if "TẮT" in l or "Máy bạn" in l or "Internet" in l][:5])
            t = await luu_cai_dat(pa, True, "14.224, 10.8.0.0/24")
            ok("\"14.224\" không phải IP" in t and "Đang TẮT chặn" in t, "I3 IP thêm sai dạng \"14.224\" → báo, không lưu (vẫn TẮT)", [l for l in t.split("\n") if "IP" in l][:4])
            t = await luu_cai_dat(pa, True, "14.224.175.61; 10.8.0.0/24")
            ok("Đã BẬT chặn" in t and "Đang BẬT chặn" in t, "I4 bật chặn + IP thêm (máy chủ) → Đang BẬT", [l for l in t.split("\n") if "BẬT" in l or "Lỗi" in l][:4])
            ok(await pa.locator("input[placeholder='VD: 14.224.175.61, 10.8.0.0/24']").input_value() == "14.224.175.61, 10.8.0.0/24", "I4b IP thêm lưu gọn 1 dòng \"14.224.175.61, 10.8.0.0/24\"")
            await pa.screenshot(path=f"internet_settings_{OUT}.png")

            ctx, pg = await login(b, "gc01", "123456", NET)
            t = await pg.inner_text("body")
            ok("/login" in pg.url and "error=5" in pg.url and "chỉ đăng nhập được trong mạng nội bộ" in t, "I5 BẬT: gc01 từ Internet đúng mật khẩu → không vào, báo chỉ mạng nội bộ (error=5)", (pg.url, t[:300]))
            await pg.screenshot(path=f"internet_login_{OUT}.png")
            await ctx.close()
            ctx, pg = await login(b, "gc01", "sai-mat-khau", NET)
            t = await pg.inner_text("body")
            ok("error=1" in pg.url and "Sai username hoặc password" in t and "mạng nội bộ" not in t, "I5b gc01 từ Internet sai mật khẩu → lời sai mật khẩu như cũ (không lộ luật Internet)", pg.url)
            await ctx.close()

            ctx, pg = await login(b, "gc01", "123456", "192.168.1.50")
            ok("/login" not in pg.url, "I6 gc01 từ LAN 192.168.1.50 đăng nhập được", pg.url)
            await pg.goto(BASE + "/hieu-suat-cong-nhan" if False else BASE + "/"); await pg.wait_for_load_state("networkidle")
            ok("/login" not in pg.url, "I6b cùng phiên trong LAN mở trang chủ được", pg.url)
            await ctx.set_extra_http_headers({"X-Forwarded-For": NET})
            await pg.goto(BASE + "/"); await pg.wait_for_load_state("networkidle")
            ok("/login" in pg.url, "I6c cùng phiên mang ra Internet (8.8.8.8) → mở trang bị đưa về /login (đăng xuất)", pg.url)
            await ctx.set_extra_http_headers({"X-Forwarded-For": "192.168.1.50"})
            await pg.goto(BASE + "/"); await pg.wait_for_load_state("networkidle")
            ok("/login" in pg.url, "I6d quay lại LAN: phải đăng nhập lại (cookie đã bị huỷ)", pg.url)
            await ctx.close()

            ctx, pg = await login(b, "kcs01", "123456", "14.224.175.61")
            ok("/login" not in pg.url, "I7 kcs01 từ IP xưởng 14.224.175.61 (trong danh sách thêm) đăng nhập được", pg.url)
            await ctx.close()
            ctx, pg = await login(b, "kcs01", "123456", "10.8.0.99")
            ok("/login" not in pg.url, "I7b kcs01 từ 10.8.0.99 (dải thêm 10.8.0.0/24) đăng nhập được", pg.url)
            await ctx.close()

            await users_tab(pa)
            pop, t = await sua_user(pa, "gc01", True)
            ok(pop == "" and "Lưu thông tin người dùng thành công" in t and "Được phép" in cell_internet(t, "gc01"),
               "I8 admin tích \"Vào từ Internet\" cho gc01 → lưu được, cột hiện \"Được phép\"", (pop[:200], cell_internet(t, "gc01")))
            row = pa.locator("tr", has=pa.locator("td", has_text="gc01")).first
            await row.locator("button[title='Sửa thông tin']").click(); await pa.wait_for_timeout(500)
            ok(await pa.locator("#chkInternet").is_checked(), "I8d mở lại popup sửa gc01 → ô \"Vào từ Internet\" đang tích (bấm Lưu không làm mất tích)")
            await pa.locator("button:has-text('Lưu thông tin')").click(); await pa.wait_for_timeout(1500)
            ok("Được phép" in cell_internet(await pa.inner_text("body"), "gc01"), "I8e sửa gc01 lần nữa không đụng ô → vẫn \"Được phép\"")
            ctx, pg = await login(b, "gc01", "123456", NET)
            ok("/login" not in pg.url, "I8b gc01 (đã tích) từ Internet đăng nhập được", pg.url)
            await pg.goto(BASE + "/"); await pg.wait_for_load_state("networkidle")
            ok("/login" not in pg.url, "I8c gc01 (đã tích) từ Internet mở trang tiếp được", pg.url)
            await ctx.close()

            ctx, pg = await login(b, "admin", "admin123", NET)
            ok("error=5" in pg.url, "I9 admin (chưa tích) từ Internet → bị chặn như mọi người (admin cũng theo ô tích)", pg.url)
            await ctx.close()

            await users_tab(pa)
            t = await luu_cai_dat(pa, False, "14.224.175.61, 10.8.0.0/24")
            ok("Đang TẮT chặn" in t, "I10 TẮT chặn (từ máy chủ)", [l for l in t.split("\n") if "TẮT" in l][:3])
            cN, pn = await login(b, "admin", "admin123", NET)
            ok("/login" not in pn.url, "I10b TẮT: admin từ Internet đăng nhập được", pn.url)
            t = await users_tab(pn)
            ip_line = [l for l in t.split("\n") if "Máy bạn đang vào" in l]
            ok(any("8.8.8.8" in l for l in ip_line) and "Internet" in " ".join(ip_line), "I10c trang Cài đặt mở từ Internet hiện đúng IP 8.8.8.8 → Internet", ip_line)
            t = await luu_cai_dat(pn, True, "14.224.175.61, 10.8.0.0/24")
            ok("Không bật" in t and "Đang TẮT chặn" in t, "I10d admin (chưa tích) đang ở Internet bật chặn → từ chối (không tự khoá mình), vẫn TẮT", [l for l in t.split("\n") if "bật" in l.lower()][:3])

            pop, t = await sua_user(pn, "admin", True)
            ok(pop == "" and "Được phép" in cell_internet(t, "admin"), "I11 admin tự tích \"Vào từ Internet\" cho mình (đang ở Internet) → lưu được", (pop[:200], cell_internet(t, "admin")))
            t = await luu_cai_dat(pn, True, "14.224.175.61, 10.8.0.0/24")
            ok("Đã BẬT chặn" in t and "Đang BẬT chặn" in t, "I11b đã tích → bật chặn từ Internet được", [l for l in t.split("\n") if "BẬT" in l or "Không" in l][:3])
            pop, t = await sua_user(pn, "admin", False)
            ok("Không lưu" in pop and "Vào từ mạng xưởng" in pop, "I11c đang ở Internet tự bỏ tích của mình khi bật chặn → từ chối (popup báo)", pop[:300])
            if await pn.locator("button:has-text('Hủy')").count(): await pn.locator("button:has-text('Hủy')").first.click()
            await pn.goto(BASE + "/"); await pn.wait_for_load_state("networkidle")
            ok("/login" not in pn.url, "I11d admin vẫn dùng tiếp được từ Internet (không tự khoá)", pn.url)
            await pn.screenshot(path=f"internet_admin_net_{OUT}.png")

            # I12 [rà độc lập T2] trang đang mở (mạch Blazor) của người ở Internet: Admin bỏ tích → về /login trong ~1 phút, không cần bấm gì
            cG, pgG = await login(b, "gc01", "123456", NET)   # gc01 đang được tích (I8), công tắc đang BẬT (I11b)
            await pgG.goto(BASE + "/"); await pgG.wait_for_load_state("networkidle"); await pgG.wait_for_timeout(1500)
            ok("/login" not in pgG.url, "I12 gc01 (đã tích) ở Internet mở trang chủ (mạch Blazor đang chạy)", pgG.url)
            await users_tab(pa)
            pop, t = await sua_user(pa, "gc01", False)
            ok(pop == "" and "Chỉ mạng xưởng" in cell_internet(t, "gc01"), "I12b admin (máy chủ) bỏ tích gc01", (pop[:200], cell_internet(t, "gc01")))
            for _ in range(45):
                await pgG.wait_for_timeout(2000)
                if "/login" in pgG.url: break
            ok("/login" in pgG.url, "I12c trang gc01 đang mở ở Internet tự về /login trong ~1 phút (kiểm mạch theo IP lúc kết nối)", pgG.url)
            cL, pgL = await login(b, "htsp01", "123456", "192.168.1.60")
            await pgL.goto(BASE + "/"); await pgL.wait_for_load_state("networkidle")
            await pgL.wait_for_timeout(65000)
            ok("/login" not in pgL.url, "I12d htsp01 (chưa tích) mở trang trong LAN 65 giây: vẫn dùng được (kiểm mạch không đá nhầm người trong xưởng)", pgL.url)
            # I13 công tắc "Vào từ Internet" bấm thẳng trên bảng (Hùng 13:55)
            await users_tab(pa)
            sw = pa.locator("tr", has=pa.locator("td", has_text="htsp01")).first.locator("input[role=switch]")
            ok(not await sw.is_checked(), "I13 bảng: công tắc htsp01 đang tắt")
            await sw.click(); await pa.wait_for_timeout(1500)
            t = await pa.inner_text("body")
            ok("Được phép" in cell_internet(t, "htsp01") and await pa.locator(".alert-success").count() == 0 and await pa.locator(".mes-modal").count() == 0,
               "I13b bấm công tắc trên bảng → lưu ngay, cột \"Được phép\", không popup, không thông báo (Hùng 14:00)", cell_internet(t, "htsp01"))
            c3, p3 = await login(b, "htsp01", "123456", NET)
            ok("/login" not in p3.url, "I13c htsp01 từ Internet đăng nhập được sau khi bật trên bảng", p3.url)
            await c3.close()
            await users_tab(pn)
            swA = pn.locator("tr", has=pn.locator("td", has_text="admin")).first.locator("input[role=switch]")
            await swA.click(); await pn.wait_for_timeout(1500)
            t = await pn.inner_text("body")
            ok("Không lưu" in t and await swA.is_checked() and "Được phép" in cell_internet(t, "admin"), "I13d admin ở Internet bấm tắt công tắc của chính mình trên bảng → báo không lưu, công tắc quay lại BẬT", (await swA.is_checked(), cell_internet(t, "admin"), await swA.count()))
        except Exception as e:
            ok(False, "I! dừng giữa chừng — lỗi bấm trang", repr(e)[:300])
        await b.close()
    print(f"\nKẾT QUẢ {OUT}: " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))
asyncio.run(main())

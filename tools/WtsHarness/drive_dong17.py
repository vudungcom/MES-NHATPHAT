# [DONG17-GHI-DU 2026-12-14] Dòng 17 "ghi đủ giờ sửa mới giao" + cộng dồn Số lượng theo (bộ phận, vụ) — bấm trang thật (harness EF giả).
#   Nguồn: KHÁCH 12/12 Câu hỏi 6 (6.1–6.4 A); HÙNG 14/12 16:43 cho Claude tự quyết.
#   Dữ liệu: POST /harness/act-seed (PO-ACTA vụ A: Gia công giữ 3, HTSP giữ 2) + POST /harness/dong17-moc (mốc áp luật hôm qua → vụ A áp luật).
#   P  trang Nhập WTS (gc01): "tối đa 3" → ghi giờ 2 → mở lại: vụ "· đã ghi giờ 2", "tối đa 1", ghi 2 bị chặn "tối đa 1"
#   G  trang Giao nhận (admin, Gia công): Hàng lỗi → ô Hàng lỗi → Sửa tại bộ phận mình → dòng "Đã ghi giờ sửa 2 chiếc · còn được bấm Kết quả sửa 2 chiếc";
#      Sửa đạt 3 → đỏ + nút Xác nhận khoá; Sửa đạt 2 → lưu → Gia công còn giữ 1; mở lại → "còn được bấm 0"
# Chạy: rundrv.sh /tmp/h 5101 drive_dong17.py new   (bản cũ không có dòng / chặn → SAI)
import sys, asyncio, json, urllib.request
from playwright.async_api import async_playwright
PORT = sys.argv[1]; OUT = sys.argv[2] if len(sys.argv) > 2 else "new"; BASE = f"http://127.0.0.1:{PORT}"; fails = 0
def get(path): return json.loads(urllib.request.urlopen(BASE + path).read().decode())
def post(path): return json.loads(urllib.request.urlopen(urllib.request.Request(BASE + path, data=b"", method="POST")).read().decode())
def ok(c, n, i=""):
    global fails
    if not c: fails += 1
    print(("  ĐẠT  " if c else "  SAI  ") + n + (("\n         → " + str(i)[:700]) if (not c and i != "") else ""))

async def login(ctx, user, pw, path):
    pg = await ctx.new_page(); await pg.set_viewport_size({"width": 1900, "height": 1200})
    await pg.goto(BASE + "/login"); await pg.fill("#username", user); await pg.fill("#password", pw)
    await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
    await pg.goto(BASE + path); await pg.wait_for_timeout(2500)
    return pg
async def open_act(pg):
    await pg.click("button:has-text('Việc không ra sản phẩm')"); await pg.wait_for_timeout(1200)
    return pg.locator("#wts-act-form")
async def fill(form, sel, v, n=0):
    el = form.locator(sel).nth(n); await el.fill(v); await el.press("Tab"); await form.page.wait_for_timeout(700)
async def case_opts(form): return await form.locator("select").first.locator("option").evaluate_all("els => els.map(e => e.value + ' | ' + e.textContent)")
async def err(form):
    e = form.locator("div.text-danger.small"); return (await e.first.inner_text()) if await e.count() else ""
async def pick_case(form, vu):
    sel = form.locator("select").first
    for _ in range(30):
        if await sel.locator(f"option[value='{vu}']").count(): break
        await form.page.wait_for_timeout(200)
    await sel.select_option(str(vu)); await form.page.wait_for_timeout(700)
async def save(form):
    await form.locator("button:has-text('Lưu')").first.click(); await form.page.wait_for_timeout(1500)
def modal(pg): return pg.locator(".mes-modal").last
async def open_giao(pg, po, group):
    await pg.locator("tr", has_text=po).first.locator("button:has-text('Giao')").first.click(); await pg.wait_for_timeout(1500)
    m = modal(pg)
    if await m.locator("select").count():
        await m.locator("select").first.select_option(label=group); await pg.wait_for_timeout(900)
    return m
async def to_sua(pg, m):
    await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(700)
    await m.locator("button.gn-cellbtn", has_text="Đang giữ ở ô Hàng lỗi").first.click(); await pg.wait_for_timeout(800)
    await m.locator("div.row.g-1 button.gn-cellbtn", has_text="Sửa tại bộ phận mình").first.click(); await pg.wait_for_timeout(800)

async def main():
    st = post("/harness/act-seed"); post("/harness/dong17-moc")
    vuA = st["vuA"]
    ok(st["gcA"] == 3 and st["htspA"] == 2, "Dữ liệu: vụ A Gia công giữ 3, HTSP giữ 2; mốc áp luật hôm qua", st)
    errs = []
    async with async_playwright() as p:
        b = await p.chromium.launch(); ctx = await b.new_context()

        print("STEP P1 gc01 — Nhập WTS: ghi giờ sửa 2, mở lại thấy cộng dồn")
        pg = await login(ctx, "gc01", "123456", "/hieu-suat-cong-nhan"); pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.click("button:has-text('Ca 1')"); await pg.wait_for_timeout(800)
        form = await open_act(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[placeholder='HH:mm']", "14:00", 0); await fill(form, "input[placeholder='HH:mm']", "14:20", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTA · PART-ACT")
        await pick_case(form, vuA)
        ok("tối đa 3" in await form.inner_text(), "P1 chưa ghi giờ: gợi ý 'tối đa 3'", (await form.inner_text())[-300:])
        await fill(form, "#actQty", "2"); await save(form)
        s1 = get("/harness/act")
        ok(any(x["user"] == "gc01" and x["ngCaseId"] == vuA and float(x["qty"]) == 2 for x in s1["rows"]) and await pg.locator("#wts-act-form").count() == 0,
           "P2 ghi giờ 2 → lưu", s1["rows"])
        form = await open_act(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[placeholder='HH:mm']", "14:30", 0); await fill(form, "input[placeholder='HH:mm']", "14:50", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTA · PART-ACT")
        co = await case_opts(form)
        ok(any(o.startswith(str(vuA) + " |") and "đang giữ 3 · đã ghi giờ 2" in o for o in co), "P3 ô vụ: 'đang giữ 3 · đã ghi giờ 2'", co)
        await pick_case(form, vuA)
        ok("tối đa 1" in await form.inner_text(), "P4 gợi ý 'tối đa 1' (3 − đã ghi 2 chưa bấm Kết quả sửa)", (await form.inner_text())[-300:])
        await fill(form, "#actQty", "2"); await save(form)
        e = await err(form)
        ok("đã ghi giờ sửa 2 chiếc chưa bấm Kết quả sửa — Số lượng tối đa 1" in e, "P5 ghi thêm 2 → máy chủ chặn 'tối đa 1'", e)
        await form.locator("button:has-text('Hủy')").click(); await pg.wait_for_timeout(400)
        await pg.close()

        print("STEP G admin — Giao nhận: form Sửa tại bộ phận mình hiện số đã ghi giờ, chặn vượt")
        pg = await login(ctx, "admin", "admin123", "/handover"); pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.wait_for_timeout(2500)
        m = await open_giao(pg, "PO-ACTA", "Gia công")
        await to_sua(pg, m)
        t = await m.inner_text()
        ok("Đã ghi giờ sửa 2 chiếc · còn được bấm Kết quả sửa 2 chiếc" in t, "G1 dòng 'Đã ghi giờ sửa 2 chiếc · còn được bấm Kết quả sửa 2 chiếc'", t[-700:])
        inp = m.locator("input.border-success").first
        await inp.fill("3"); await inp.press("Tab"); await pg.wait_for_timeout(700)
        okb = m.locator(".mes-modal-footer button.btn-primary").first
        t = await m.inner_text()
        ok(await okb.is_disabled() and "vượt số đã ghi giờ sửa chưa bấm (2)" in t, "G2 Sửa đạt 3 > 2 → báo vượt, nút Xác nhận khoá", t[-500:])
        await inp.fill("2"); await inp.press("Tab"); await pg.wait_for_timeout(700)
        ok(not await okb.is_disabled(), "G3 Sửa đạt 2 → nút Xác nhận mở", (await m.inner_text())[-500:])
        await okb.click(); await pg.wait_for_timeout(2500)
        s2 = get("/harness/act")
        ok(s2["gcA"] == 1 and await pg.locator(".mes-modal").count() == 0, "G4 lưu Kết quả sửa 2 → Gia công còn giữ 1", s2)
        m = await open_giao(pg, "PO-ACTA", "Gia công")
        await to_sua(pg, m)
        t = await m.inner_text()
        ok("Đã ghi giờ sửa 2 chiếc · còn được bấm Kết quả sửa 0 chiếc" in t, "G5 mở lại: 'còn được bấm 0'", t[-500:])
        await b.close()
    ok(not errs, "Không lỗi JS trang", errs[:3])
    print(f"\nKẾT QUẢ drive_dong17 ({OUT}): " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))
asyncio.run(main())

# [ACT-SL-VU 12/12/2026] Dòng 17 — form "Việc không ra sản phẩm" trang WTS thật (KHÁCH 12/12 Câu hỏi 2 A + 3 A, giới hạn "đang giữ"):
#   danh sách PO / mã vụ chỉ cái bộ phận đang giữ hàng lỗi (ô Hàng lỗi + Hàng sửa), mã vụ bắt buộc khi có PO, ô Số lượng (tối đa = số đang giữ của vụ),
#   Workflow OFF vượt số → vẫn lưu + cảnh báo; dòng đã lưu hiện "· n chiếc", Sửa dòng mở lại đúng Số lượng.
#   Dữ liệu: POST /harness/act-seed (Stubs/HarnessAct.cs) — PO-ACTA vụ A (Gia công giữ 3, HTSP giữ 2), PO-ACTB không lỗi, PO-ACTF (OFF) vụ F Gia công giữ 2.
# Chạy: python3 drive_act.py <port> new   (chỉ bản mới; bản cũ không có ô Số lượng → SAI)
import sys, asyncio, json, urllib.request
from playwright.async_api import async_playwright
PORT = sys.argv[1]; OUT = sys.argv[2]; BASE = f"http://127.0.0.1:{PORT}"; fails = 0
def get(path): return json.loads(urllib.request.urlopen(BASE + path).read().decode())
def post(path): return json.loads(urllib.request.urlopen(urllib.request.Request(BASE + path, method="POST")).read().decode())
def ok(c, n, i=""):
    global fails
    if not c: fails += 1
    print(("  ĐẠT  " if c else "  SAI  ") + n + (("\n         → " + str(i)[:400]) if (not c and i != "") else ""))

async def login(ctx, user, pw):
    pg = await ctx.new_page(); await pg.set_viewport_size({"width": 1900, "height": 1200})
    await pg.goto(BASE + "/login"); await pg.fill("#username", user); await pg.fill("#password", pw)
    await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
    await pg.goto(BASE + "/hieu-suat-cong-nhan"); await pg.wait_for_timeout(2000)
    await pg.click("button:has-text('Ca 1')"); await pg.wait_for_timeout(800)
    return pg
async def open_form(pg):
    await pg.click("button:has-text('Việc không ra sản phẩm')"); await pg.wait_for_timeout(1200)
    return pg.locator("#wts-act-form")
async def fill(form, sel, v, n=0):
    el = form.locator(sel).nth(n); await el.fill(v); await el.press("Tab"); await form.page.wait_for_timeout(700)   # Tab = change thật 1 lần (dispatch_event + rời ô sau đó = change lần 2 → đặt lại vụ)
async def po_opts(form): return await form.locator("#actPoList option").evaluate_all("els => els.map(e => e.value + ' | ' + e.textContent)")
async def case_opts(form): return await form.locator("select").first.locator("option").evaluate_all("els => els.map(e => e.value + ' | ' + e.textContent)")
async def err(form):
    e = form.locator("div.text-danger.small"); return (await e.first.inner_text()) if await e.count() else ""
async def pick_case(form, vu):
    sel = form.locator("select").first
    for _ in range(30):
        if await sel.locator(f"option[value='{vu}']").count(): break
        await form.page.wait_for_timeout(200)
    await sel.select_option(str(vu)); await form.page.wait_for_timeout(700)
    return await form.locator("select").first.input_value()
async def save(form):
    await form.locator("button:has-text('Lưu')").first.click(); await form.page.wait_for_timeout(1500)

async def main():
    st = post("/harness/act-seed")
    noA, noF, vuA, vuF = st["noA"], st["noF"], st["vuA"], st["vuF"]
    ok(st["gcA"] == 3 and st["htspA"] == 2, "Dữ liệu: vụ A Gia công giữ 3, HTSP giữ 2", st)
    async with async_playwright() as p:
        b = await p.chromium.launch(); ctx = await b.new_context()

        print("STEP A1 gc01 — danh sách PO chỉ PO Gia công đang giữ hàng lỗi")
        pg = await login(ctx, "gc01", "123456"); form = await open_form(pg)
        opts = await po_opts(form)
        ok(any(o.startswith("PO-ACTA · PART-ACT") and "đang giữ 3 chiếc lỗi" in o for o in opts) and any(o.startswith("PO-ACTF · ") for o in opts)
           and not any(o.startswith("PO-ACTB") for o in opts), "A1 PO-ACTA (giữ 3) + PO-ACTF hiện; PO-ACTB (không lỗi) không hiện", opts[:8])
        ok(await form.locator("#actQty").is_disabled(), "A1b ô Số lượng khoá khi chưa chọn PO")

        print("STEP A2 chọn mã SH + PO-ACTA → vụ chỉ cái Gia công giữ, Số lượng tối đa 3")
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[placeholder='HH:mm']", "14:00", 0); await fill(form, "input[placeholder='HH:mm']", "14:20", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTA · PART-ACT")
        co = await case_opts(form)
        ok(any(o.startswith(str(vuA) + " |") and "đang giữ 3" in o for o in co) and len([o for o in co if o.split(" |")[0]]) == 1, "A2 ô vụ: 1 vụ, 'đang giữ 3'", co)
        ok(not await form.locator("#actQty").is_disabled(), "A2b ô Số lượng mở khi có PO")
        await save(form)
        ok("phải chọn vụ lỗi" in await err(form), "A3 có PO chưa chọn vụ → báo bắt buộc vụ", await err(form))
        await pick_case(form, vuA)
        hint = await form.inner_text()
        ok("tối đa 3" in hint, "A4 chọn vụ → gợi ý 'tối đa 3'", hint[-300:])
        await save(form)
        ok("Nhập Số lượng" in await err(form), "A5 chưa nhập Số lượng → báo", await err(form))
        await fill(form, "#actQty", "4"); await save(form)
        ok("Gia công đang giữ 3 chiếc — Số lượng tối đa 3" in await err(form), "A6 Số lượng 4 > 3 → máy chủ chặn", await err(form))
        await fill(form, "#actQty", "3"); await save(form)
        s1 = get("/harness/act")
        r = [x for x in s1["rows"] if x["user"] == "gc01" and x["po"] == "PO-ACTA"]
        ok(len(r) == 1 and r[0]["ngCaseId"] == vuA and float(r[0]["qty"]) == 3 and await pg.locator("#wts-act-form").count() == 0, "A7 Số lượng 3 → lưu, form đóng; DB Qty 3 + vụ A", s1["rows"])
        body = await pg.locator("body").inner_text()
        ok(f"sửa {noA}" in body and "· 3 chiếc" in body, "A8 bảng dòng đã lưu: 'sửa VL… · … · 3 chiếc'", body[:200])
        ok(s1["gcA"] == 3 and s1["htspA"] == 2, "A9 sổ không đổi (Số lượng chỉ tra cứu)", s1)

        print("STEP A10 Sửa dòng — mở lại đúng PO, vụ, Số lượng 3")
        await pg.locator("tr", has_text=f"sửa {noA}").locator("button[title='Sửa lại']").first.click(); await pg.wait_for_timeout(1500)
        form = pg.locator("#wts-act-form")
        ok(await form.locator("#actQty").input_value() == "3" and await form.locator("select").first.input_value() == str(vuA), "A10 form sửa: Số lượng 3 + vụ A",
           (await form.locator("#actQty").input_value(), await form.locator("select").first.input_value()))
        await form.locator("button:has-text('Hủy')").click(); await pg.wait_for_timeout(400)

        print("STEP A11 PO Workflow OFF: Số lượng 5 > đang giữ 2 → vẫn lưu + cảnh báo")
        form = await open_form(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[placeholder='HH:mm']", "14:30", 0); await fill(form, "input[placeholder='HH:mm']", "14:50", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTF · PART-ACT")
        print("   vụ chọn:", await pick_case(form, vuF))
        await fill(form, "#actQty", "5"); await save(form)
        body = await pg.locator("body").inner_text()
        s2 = get("/harness/act")
        ok(any(x["po"] == "PO-ACTF" and float(x["qty"]) == 5 for x in s2["rows"]) and "Workflow OFF" in body and "Số lượng tối đa 2" in body,
           "A11 OFF: lưu Qty 5 + cảnh báo 'Số lượng tối đa 2 … Workflow OFF'", (s2["rows"], body[:300]))
        await pg.close()

        print("STEP B1 htsp01 — vụ A HTSP giữ 2 (ô Hàng sửa); PO-ACTF (HTSP không giữ) không hiện")
        pg = await login(ctx, "htsp01", "123456"); form = await open_form(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        opts = await po_opts(form)
        ok(any(o.startswith("PO-ACTA") and "đang giữ 2 chiếc lỗi" in o for o in opts) and not any(o.startswith("PO-ACTF") for o in opts), "B1 HTSP: PO-ACTA (giữ 2), không PO-ACTF", opts[:8])
        await fill(form, "input[placeholder='HH:mm']", "15:00", 0); await fill(form, "input[placeholder='HH:mm']", "15:20", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTA · PART-ACT")
        co = await case_opts(form)
        ok(any(o.startswith(str(vuA) + " |") and "đang giữ 2" in o for o in co), "B2 ô vụ HTSP: 'đang giữ 2'", co)
        await pick_case(form, vuA)
        await fill(form, "#actQty", "3"); await save(form)
        ok("Số lượng tối đa 2" in await err(form), "B3 HTSP Số lượng 3 > 2 → chặn", await err(form))
        await fill(form, "#actQty", "2"); await save(form)
        s3 = get("/harness/act")
        ok(any(x["user"] == "htsp01" and x["ngCaseId"] == vuA and float(x["qty"]) == 2 for x in s3["rows"]), "B4 HTSP Số lượng 2 → lưu", s3["rows"])

        print("STEP C1 PO không giữ (gõ tay PO-ACTB) → báo bộ phận không giữ hàng lỗi")
        form = await open_form(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[list='actPoList']", "PO-ACTB · PART-ACT")
        note = await form.locator("#actHeldNote").inner_text() if await form.locator("#actHeldNote").count() else ""
        ok("không giữ hàng lỗi nào của PO này" in note, "C1 gõ PO-ACTB: dòng báo không giữ hàng lỗi", note)
        await form.locator("button:has-text('Hủy')").click(); await pg.wait_for_timeout(400)

        print("STEP C2 (rà độc lập C2) nhập Số lượng rồi bỏ PO → ô Số lượng xoá + khoá, lưu được việc chung")
        form = await open_form(pg)
        await fill(form, "input[list='actCodeList']", "SH")
        await fill(form, "input[placeholder='HH:mm']", "15:30", 0); await fill(form, "input[placeholder='HH:mm']", "15:40", 1)
        await fill(form, "input[list='actPoList']", "PO-ACTA · PART-ACT")
        await pick_case(form, vuA); await fill(form, "#actQty", "2")
        await fill(form, "input[list='actPoList']", "")
        ok(await form.locator("#actQty").input_value() == "" and await form.locator("#actQty").is_disabled(), "C2a bỏ PO → ô Số lượng trống + khoá",
           await form.locator("#actQty").input_value())
        await save(form)
        s4 = get("/harness/act")
        ok(any(x["user"] == "htsp01" and x["po"] is None and x["qty"] is None for x in s4["rows"]) and await pg.locator("#wts-act-form").count() == 0,
           "C2b lưu được việc chung (không PO, không Số lượng)", (await err(form)) if await pg.locator("#wts-act-form").count() else s4["rows"])
        await b.close()
    print(f"\nKẾT QUẢ drive_act ({OUT}): " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))
asyncio.run(main())

# [THEONC-NC 12/12/2026] Câu hỏi 4 (PO 0003854274) — khách 12/12 09:05 chọn cách B + ghi rõ số của NC nào; Hùng 12/12 13:04 OK kế hoạch.
#   Bảng giao nhận: ô Nhận / Giao · Hàng mới ghi thêm "+ n theo NCk" (hàng Gia công giao theo NC — máy loại trừ — tách theo NC của đoạn),
#   dưới Tồn ghi "đang ở NCk: n"; huy hiệu "theo NC n" cũ (PH1112-THEONC-SO) bỏ. Chỉ hiển thị — số chính của ô (Hàng mới) không đổi.
#   Dữ liệu: POST /harness/g6-seed (PO-LAMHO: GC NC01 → NC02 → NC03 H01 (Taro) → NC04 → NC05; HTSP nhận 10 hàng giao theo NC từ NC02;
#     WTS Taro NC 3 → OK bộ 7, 1 chiếc làm hộ bị lỗi) — như drive_g6.
#   N1 lúc đầu: Gia công Giao · Hàng mới "… + 10 theo NC03"; HTSP Nhận · Hàng mới "0 + 10 theo NC03", Tồn "đang ở NC03: 10"; Gia công Nhận · Hàng mới
#      không có "theo NC" (chưa nhận lại); không còn huy hiệu "theo NC"; số Hàng mới của ô = sổ.
#   N2 HTSP trả 7 về Gia công (form thật, như drive_g6 L2): HTSP Giao · Hàng mới "0 + 7 theo NC03", Tồn "đang ở NC03: 3".
#   N3 HTSP trả 1 chiếc làm hộ bị lỗi (form thật, như drive_g6 L3; phiếu không ghi NC nhận): HTSP Tồn "đang ở NC03: 2" (vẫn đúng NC của đoạn).
#   N4 Gia công nhận 7 vào NC04: Gia công Nhận · Hàng mới "… + 7 theo NC03".
#   Bản trước (7d4e3ca / PH1112d): N1–N4 SAI (chỉ có huy hiệu "theo NC 10" dưới Tồn).
# Chạy trên harness VỪA khởi động: python3 drive_theonc.py <port> <nhãn>
import sys, asyncio, json, re, urllib.request
from playwright.async_api import async_playwright
PORT = sys.argv[1]; OUT = sys.argv[2]
BASE = f"http://127.0.0.1:{PORT}"
fails = 0
def get(path): return json.loads(urllib.request.urlopen(BASE + path).read().decode())
def post(path): return json.loads(urllib.request.urlopen(urllib.request.Request(BASE + path, data=b"", method="POST")).read().decode())
def ok(cond, name, info=""):
    global fails
    if not cond: fails += 1
    print(("  ĐẠT  " if cond else "  SAI  ") + name + (("\n         → " + str(info)[:700]) if (not cond and info not in (None, "")) else ""))
def modal(pg): return pg.locator(".mes-modal").last
def row(pg): return pg.locator("tr", has_text="PO-LAMHO").first
async def open_form(pg, grp):
    await row(pg).locator("button:has-text('Giao')").click(); await pg.wait_for_timeout(1500)
    await modal(pg).locator("select").first.select_option(label=grp); await pg.wait_for_timeout(900)
    return modal(pg)
async def click(m, pg, text, wait=800):
    await m.locator("button.gn-cellbtn", has_text=text).first.click(); await pg.wait_for_timeout(wait)
async def close_modal(pg):
    while await pg.locator(".mes-modal").count():
        await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)
async def confirm(m, pg):
    b = m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')")
    dis = await b.is_disabled()
    if not dis: await b.click(); await pg.wait_for_timeout(2500)
    return not dis
def sane(d, name): ok(d.get("balanced") and d.get("neg") == 0, name + ": sổ cân, 0 ô âm", d)

# Thứ tự ô số dòng PO: Kho 10 ô (không có Chưa làm / Đã làm), các nhóm khác 12 ô; trong nhóm: Nhận Mới 0 … Giao Mới 5 … Tồn cuối
COLS = {"KHO": 10, "GC": 12, "HTSP": 12, "KCS": 12, "PKG": 12}
async def cells(pg):
    t = [re.sub(r"\s+", " ", (await x.inner_text())).strip() for x in await row(pg).locator("td.gn-num").all()]
    out, i = {}, 0
    for g, n in COLS.items():
        c = t[i:i + n]; i += n
        if len(c) == n: out[g] = {"nm": c[0], "gm": c[5], "ton": c[-1]}
    return out, t

async def main():
    seed = post("/harness/g6-seed"); print("seed", seed)
    d0 = get("/harness/g6"); sane(d0, "N0")
    async with async_playwright() as p:
        b = await p.chromium.launch()
        pg = await (await b.new_context()).new_page(); await pg.set_viewport_size({"width": 1900, "height": 1200})
        await pg.goto(BASE + "/login"); await pg.fill("#username", "admin"); await pg.fill("#password", "admin123")
        await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
        await pg.goto(BASE + "/handover"); await pg.wait_for_timeout(5000)

        print("[N1] lúc đầu: HTSP giữ 10 hàng giao theo NC03")
        c, raw = await cells(pg)
        gc, ht = c.get("GC", {}), c.get("HTSP", {})
        ok(gc.get("gm", "").endswith("+ 10 theo NC03") and re.match(r"^\d+ \+ 10 theo NC03$", gc.get("gm", "")),
           "N1a Gia công Giao · Hàng mới '… + 10 theo NC03'", c)
        ok(ht.get("nm") == "0 + 10 theo NC03", "N1b HTSP Nhận · Hàng mới '0 + 10 theo NC03' (mockup cách B)", c)
        ok("đang ở NC03: 10" in ht.get("ton", ""), "N1c HTSP Tồn có dòng 'đang ở NC03: 10'", c)
        ok("theo NC" not in gc.get("nm", ""), "N1d Gia công Nhận · Hàng mới chưa có 'theo NC' (chưa nhận lại)", c)
        bd = [(await x.inner_text()).strip() for x in await row(pg).locator("span.gn-badge", has_text="theo NC").all()]
        ok(bd == [], "N1e huy hiệu 'theo NC' cũ dưới Tồn đã bỏ", bd)
        gnum = gc.get("gm", "").split(" ")[0]
        ok(gnum == str(int(d0.get("gc", {}).get("hienGiaoMoi", -1))) if "gc" in d0 and "hienGiaoMoi" in d0["gc"] else gnum.isdigit(),
           "N1f số chính ô Gia công Giao · Hàng mới vẫn là số Hàng mới (không cộng hàng theo NC)", [gnum, d0.get("gc")])

        # [THEONC-GIAITHICH 12/12] bấm ô "0 + 10 theo NC03" (bật Hiện công thức): khung giải thích thêm phần theo NC (trước chỉ phần Hàng mới)
        await pg.click("button:has-text('Hiện công thức')"); await pg.wait_for_timeout(800)
        tds = row(pg).locator("td.gn-num")
        await tds.nth(COLS["KHO"] + COLS["GC"] + 0).click(); await pg.wait_for_timeout(800)   # HTSP Nhận · Hàng mới
        ex = await pg.locator(".gn-explain").inner_text() if await pg.locator(".gn-explain").count() else ""
        tn = await pg.locator("#gnExplainTnc").inner_text() if await pg.locator("#gnExplainTnc").count() else ""
        ok("Nhận · Giao theo NC" in tn and "NC03 10" in tn and "Gia công giao theo NC" in tn, "N1g bấm HTSP Nhận '0 + 10 theo NC03': khung giải thích thêm phần theo NC (NC03 10 + chứng từ)", [tn[:300], ex[:200]])
        await tds.nth(COLS["KHO"] + 5).click(); await pg.wait_for_timeout(800)   # Gia công Giao · Hàng mới
        tn = await pg.locator("#gnExplainTnc").inner_text() if await pg.locator("#gnExplainTnc").count() else ""
        ok("Giao · Giao theo NC" in tn and "NC03 10" in tn, "N1h bấm Gia công Giao '… + 10 theo NC03': phần theo NC", tn[:300])
        await tds.nth(0).click(); await pg.wait_for_timeout(800)   # Kho Nhận · Hàng mới (không theo NC)
        ok(await pg.locator(".gn-explain").count() == 1 and await pg.locator("#gnExplainTnc").count() == 0, "N1i ô không có 'theo NC': không có phần giải thích theo NC")
        await pg.click("button:has-text('Ẩn công thức')"); await pg.wait_for_timeout(600)

        print("[N2] HTSP trả 7 về Gia công (NC04)")
        m = await open_form(pg, "HTSP")
        await click(m, pg, "Hàng tốt")
        await click(m, pg, "Đang giữ hàng Gia công giao theo NC")
        qty = m.locator("input[type=number]").first
        await qty.fill("7"); await qty.press("Tab"); await pg.wait_for_timeout(400)
        okc = await confirm(m, pg); await close_modal(pg)
        d1 = get("/harness/g6"); sane(d1, "N2a")
        await pg.reload(); await pg.wait_for_timeout(4500)
        c, raw = await cells(pg); ht = c.get("HTSP", {})
        ok(okc and ht.get("gm") == "0 + 7 theo NC03", "N2b HTSP Giao · Hàng mới '0 + 7 theo NC03'", c)
        ok("đang ở NC03: 3" in ht.get("ton", ""), "N2c HTSP Tồn 'đang ở NC03: 3' (10 − 7)", c)

        print("[N3] HTSP trả 1 chiếc làm hộ bị lỗi về Gia công (phiếu không ghi NC nhận)")
        m = await open_form(pg, "HTSP")
        await click(m, pg, "Hàng lỗi")
        await click(m, pg, "Hàng làm hộ bị lỗi")
        await click(m, pg, "Gửi bộ phận khác sửa")
        okc = await confirm(m, pg); await close_modal(pg)
        d2 = get("/harness/g6"); sane(d2, "N3a")
        await pg.reload(); await pg.wait_for_timeout(4500)
        c, raw = await cells(pg); ht = c.get("HTSP", {})
        ok(okc and d2.get("lamHoGiu") == 2 and "đang ở NC03: 2" in ht.get("ton", ""), "N3b HTSP Tồn 'đang ở NC03: 2' (chiếc lỗi trả về vẫn tính đúng đoạn NC03)", [d2.get("lamHoGiu"), c])

        print("[N4] Gia công nhận 7 hàng trả về")
        ret = [x for x in d2["txs"] if x["purpose"] == "HELP_RETURN" and x["fromCell"] is None]
        rid = ret[0]["handoverTxId"] if ret else None
        await row(pg).locator("button:has-text('Nhận')").click(); await pg.wait_for_timeout(1500)
        m = modal(pg)
        if await m.locator("select").count():
            await m.locator("select").first.select_option(label="Gia công"); await pg.wait_for_timeout(1500)
        hdr = m.locator("div[style*='cursor:pointer']", has_text="Còn: 7 chiếc").first
        if await hdr.count(): await hdr.click(); await pg.wait_for_timeout(1200)
        nums = [x for x in await m.locator("input[type=number]").all() if await x.is_enabled() and await x.is_visible()]
        if nums:
            await nums[0].fill("7"); await nums[0].dispatch_event("change"); await pg.wait_for_timeout(500)
        bt = m.locator("button.btn-success:has-text('Xác nhận'), button:has-text('Xác nhận nhận')").first
        if await bt.count(): await bt.click(); await pg.wait_for_timeout(2500)
        er = await m.locator(".alert-danger").all_inner_texts() if await pg.locator(".mes-modal").count() else []
        if er: print("   lỗi:", er)
        await close_modal(pg)
        d3 = get("/harness/g6"); sane(d3, "N4a")
        rr = [r for r in d3["recs"] if r["handoverTxId"] == rid]
        await pg.reload(); await pg.wait_for_timeout(4500)
        c, raw = await cells(pg); gc = c.get("GC", {})
        ok(len(rr) == 1 and re.match(r"^\d+ \+ 7 theo NC03$", gc.get("nm", "")), "N4b Gia công Nhận · Hàng mới '… + 7 theo NC03'", [rr, c])
        await b.close()
    print(f"KẾT QUẢ drive_theonc ({OUT}): " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))
asyncio.run(main())

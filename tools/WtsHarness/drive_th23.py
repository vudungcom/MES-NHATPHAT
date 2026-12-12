# [TH23-KN 2026-12-11] Bấm trang Giao nhận thật (harness EF giả, luật MỚI: POST /harness/tulap?v=false) — lỗi đếm lúc nhận: bên nhận không nhận chiếc lỗi.
#   Mockup PH1112_TH3 bước 1–2: Kho giao Gia công 20 → Gia công nhận 17 đạt + 3 lỗi (chọn loại lỗi) →
#   A1 form Nhận: ô "Nơi làm lỗi" chỉ đọc = Kho, ghi chú "ở lại ô Hàng lỗi của Kho … không phải bấm Nhận"
#   A2 lưu được; DB: KHÔNG có phiếu trả tự lập (NG_RETURN / SourceReceiveId), 1 lần nhận 17 + 3
#   A3 Lịch sử phiếu: dòng lần nhận ghi "không nhận" (không "phiếu trả")
#   A4 trang không lỗi; sổ cân, 0 ô âm (harness/ledger)
#   A5 [PH1112C-LS-GOP 2026-12-11] Kho tự sửa đạt 2 chiếc lỗi đó + "Đạt → giao đến" Gia công (form thật qua POST /harness/lsgop) → Lịch sử phiếu hiện 1 THẺ:
#      thẻ phiếu Kho → Gia công 2 có khối "Cùng lần lưu: Kết quả sửa #…" (+ nút Huỷ Kết quả sửa), không còn thẻ "Kết quả sửa" rời (mockup D6: 1 dòng);
#      lọc theo mã vụ vẫn thấy thẻ đó (rà độc lập T1)
#   Số từng ô bảng (Hien*) kiểm ở GiaoNhanFuzz th23 (cùng thuộc tính trang đọc). Nguồn: KHÁCH 11/12 (PH1112_TH3); HÙNG 11/12 14:30.
# Chạy: python3 drive_th23.py <port> <nhãn>   (rundrv.sh /tmp/h 5131 drive_th23.py new)
import sys, asyncio, json, urllib.request
from playwright.async_api import async_playwright
PORT = sys.argv[1]; OUT = sys.argv[2] if len(sys.argv) > 2 else "new"
BASE = f"http://127.0.0.1:{PORT}"
fails = 0

def get(path): return json.loads(urllib.request.urlopen(BASE + path).read().decode())
def post(path): return json.loads(urllib.request.urlopen(urllib.request.Request(BASE + path, data=b"", method="POST")).read().decode())
def ok(cond, name, info=""):
    global fails
    if not cond: fails += 1
    print(("  ĐẠT  " if cond else "  SAI  ") + name + (("\n         → " + str(info)[:700]) if info not in (None, "") and not cond else ""))
def modal(pg): return pg.locator(".mes-modal").last
def row(pg, po): return pg.locator("tr", has_text=po).first

def txs_of(po):
    d = get("/harness/dump")
    det = [x for x in d["podet"] if x["purchaseOrder"] == po][0]["khPlanDetailId"]
    txs = [t for t in d["gntx"] if t["khPlanDetailId"] == det]
    tids = {t["handoverTxId"] for t in txs}
    return txs, [r for r in d["gnrec"] if r["handoverTxId"] in tids]

async def main():
    post("/harness/tulap?v=false")
    ids = {x["purchaseOrder"]: x["khPlanDetailId"] for x in post("/harness/pe-seed")}
    po = "PO-PE1"
    errs = []
    async with async_playwright() as p:
        b = await p.chromium.launch()
        pg = await (await b.new_context()).new_page(); await pg.set_viewport_size({"width": 1800, "height": 1200})
        pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.goto(BASE + "/login"); await pg.fill("#username", "admin"); await pg.fill("#password", "admin123")
        await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
        await pg.goto(BASE + "/handover"); await pg.wait_for_timeout(5000)

        print("[A0] Kho giao Gia công 20 (Hàng tốt → Phôi còn)")
        await row(pg, po).locator("button:has-text('Giao')").click(); await pg.wait_for_timeout(1500)
        m = modal(pg)
        await m.locator("select").first.select_option(label="Kho"); await pg.wait_for_timeout(900)
        await m.locator("button.gn-cellbtn", has_text="Hàng tốt").first.click(); await pg.wait_for_timeout(700)
        await m.locator("button.gn-cellbtn", has_text="Phôi còn (chưa giao)").first.click(); await pg.wait_for_timeout(700)
        await m.locator("select", has=pg.locator("option", has_text="Chọn nhóm nhận")).first.select_option(label="Gia công"); await pg.wait_for_timeout(700)
        q = m.locator("input[type=number]").first; await q.fill("20"); await q.dispatch_event("change"); await pg.wait_for_timeout(400)
        await m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')").click(); await pg.wait_for_timeout(2500)
        txs, _ = txs_of(po)
        ok(len(txs) == 1 and float(txs[0]["qtyIssued"]) == 20, "A0 phiếu Kho → Gia công 20", txs)
        while await pg.locator(".mes-modal").count():
            await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)

        print("[A1] Gia công nhận 17 đạt + 3 lỗi")
        await pg.reload(); await pg.wait_for_timeout(4000)
        await row(pg, po).locator("button:has-text('Nhận')").first.click(); await pg.wait_for_timeout(1500)
        m = modal(pg)
        if await m.locator("select").count():
            await m.locator("select").first.select_option(label="Gia công"); await pg.wait_for_timeout(1500)
        okq = m.locator("input.border-success")
        if await okq.count() == 0:
            await m.locator("text=Từ Kho").first.click(); await pg.wait_for_timeout(1000)
        await okq.first.fill("17"); await okq.first.dispatch_event("change"); await pg.wait_for_timeout(400)
        ngq = m.locator("input.border-danger")
        if await ngq.count() == 0: ngq = m.locator("input.border-warning")
        await ngq.first.fill("3"); await ngq.first.dispatch_event("change"); await pg.wait_for_timeout(800)
        cat = m.locator("input[list^='ngcat_']")
        if await cat.count():
            opts = await pg.evaluate("() => Array.from(document.querySelectorAll('datalist[id^=ngcat_] option')).map(o => o.value)")
            if opts: await cat.first.fill(opts[0]); await cat.first.dispatch_event("change"); await pg.wait_for_timeout(600)
        t = await m.inner_text()
        noi = await m.locator("select[disabled]").all_inner_texts()
        ok(any("Kho" in x for x in noi), "A11 ô 'Nơi làm lỗi' chỉ đọc = Kho", noi)
        ok("ở lại ô Hàng lỗi của Kho" in t and "không phải bấm Nhận" in t and "Không lập phiếu trả" in t, "A12 ghi chú: ở lại ô Hàng lỗi Kho, không lập phiếu trả, Kho không bấm Nhận", t[-900:])
        ok("Số lỗi (không nhận)" in t, "A13 nhãn 'Số lỗi (không nhận)'", t[-900:])
        await m.locator("button.btn-success:has-text('Xác nhận')").first.click(); await pg.wait_for_timeout(2500)
        er = await m.locator(".alert-danger").all_inner_texts() if await pg.locator(".mes-modal").count() else []

        print("[A2] DB")
        txs, recs = txs_of(po)
        back = [x for x in txs if x.get("sourceReceiveId") or x.get("purpose") == "NG_RETURN"]
        ok(not back, "A21 KHÔNG có phiếu trả tự lập", txs)
        ok(len(recs) == 1 and float(recs[0]["qtyOk"]) == 17 and float(recs[0]["qtyNg"]) == 3, "A22 1 lần nhận 17 + 3", [recs, er])
        led = [x for x in get("/harness/ledger") if x["po"] == po][0]["a"]
        gs = led["groups"]
        ok(led["balanced"] and not any(g["neg"] for g in gs.values()), "A23 sổ cân, 0 ô âm", led)
        ok(float(gs["KHO"]["loiGiu"]) == 3 and float(gs["GC"]["chuaLam"]) == 17, "A24 Kho Tồn hàng lỗi 3 · Gia công Chưa làm 17", gs)
        while await pg.locator(".mes-modal").count():
            await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)

        print("[A3] Lịch sử phiếu")
        await pg.reload(); await pg.wait_for_timeout(4000)
        await row(pg, po).locator("button[title='Lịch sử phiếu']").first.click(); await pg.wait_for_timeout(1800)
        lt = await modal(pg).inner_text()
        ok("không nhận" in lt and "phiếu trả" not in lt.lower().replace("không lập phiếu trả", ""), "A31 Lịch sử: lần nhận ghi 'không nhận', không có phiếu trả", lt[:1500])
        await pg.screenshot(path=f"th23_{OUT}.png")
        while await pg.locator(".mes-modal").count():
            await modal(pg).locator("button.btn-close").first.click(); await pg.wait_for_timeout(600)

        print("[A5] [PH1112C-LS-GOP] Kho tự sửa đạt 2 + Đạt → giao đến Gia công: Lịch sử 1 thẻ")
        try:
            vu = max(c["ngCaseId"] for c in get("/harness/dump")["cases"] if c["khPlanDetailId"] == ids[po] and c["originKind"] == "NHAN")
            r5 = post(f"/harness/lsgop?det={ids[po]}&vu={vu}&pass=2")
            txs, _ = txs_of(po)
            p5 = [x for x in txs if x["fromGroupCode"] == "KHO" and float(x["qtyIssued"]) == 2]
            ok(r5.get("ok") and len(p5) == 1, "A50 lưu: Kết quả sửa Kho đạt 2 + phiếu Kho → Gia công Hàng mới 2", [r5, txs])
            await pg.reload(); await pg.wait_for_timeout(4000)
            await row(pg, po).locator("button[title='Lịch sử phiếu']").first.click(); await pg.wait_for_timeout(1800)
            cards = await modal(pg).evaluate("""m => { const c = m.querySelector('div[style="display:flex;flex-direction:column"]'); if (!c) return [];
                return Array.from(c.children).map(e => e.innerText.replace(/\\s+/g, ' ').trim()); }""")
            rp_cards = [c for c in cards if c.startswith("Kết quả sửa #")]
            tx5 = [c for c in cards if c.startswith(f"#{p5[0]['handoverTxId']} ")] if p5 else []
            ok(not rp_cards, "A51 không còn thẻ \"Kết quả sửa\" rời", cards)
            ok(len(tx5) == 1 and "Cùng lần lưu:" in tx5[0] and "Kết quả sửa #" in tx5[0] and "Huỷ Kết quả sửa" in tx5[0] and "Giao: 2 chiếc" in tx5[0],
               "A52 thẻ phiếu Kho → Gia công 2 có khối \"Cùng lần lưu: Kết quả sửa #…\" + nút Huỷ Kết quả sửa", tx5 or cards)
            ok(len(cards) == 2, "A53 Lịch sử 2 thẻ: phiếu 20 · phiếu 2 (gộp Kết quả sửa) — trước gộp là 3", cards)
            # [rà độc lập T1] lọc theo mã vụ: phiếu Hàng mới Kho không mang vụ nhưng gộp Kết quả sửa của vụ → thẻ vẫn hiện (không mất Kết quả sửa / nút huỷ)
            await modal(pg).locator("select.form-select").first.select_option(value=str(vu)); await pg.wait_for_timeout(1500)
            cf = await modal(pg).evaluate("""m => { const c = m.querySelector('div[style="display:flex;flex-direction:column"]'); if (!c) return [];
                return Array.from(c.children).map(e => e.innerText.replace(/\\s+/g, ' ').trim()); }""")
            ok(any("Cùng lần lưu:" in c and "Kết quả sửa #" in c and "Huỷ Kết quả sửa" in c for c in cf), "A54 lọc mã vụ: thẻ phiếu gộp vẫn hiện Kết quả sửa + nút huỷ", cf)
        except Exception as e:
            ok(False, "A5! lỗi bấm", e)
        ok(not errs, "A4 trang không lỗi", errs)
    print(f"\nKẾT QUẢ {OUT}: " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))

asyncio.run(main())

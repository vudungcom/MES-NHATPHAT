# [TH23-KN 2026-12-11] Bấm trang Giao nhận thật (harness EF giả, luật MỚI: POST /harness/tulap?v=false) — lỗi đếm lúc nhận: bên nhận không nhận chiếc lỗi.
#   Mockup PH1112_TH3 bước 1–2: Kho giao Gia công 20 → Gia công nhận 17 đạt + 3 lỗi (chọn loại lỗi) →
#   A1 form Nhận: ô "Nơi làm lỗi" chỉ đọc = Kho, ghi chú "ở lại ô Hàng lỗi của Kho … không phải bấm Nhận"
#   A2 lưu được; DB: KHÔNG có phiếu trả tự lập (NG_RETURN / SourceReceiveId), 1 lần nhận 17 + 3
#   A3 Lịch sử phiếu: dòng lần nhận ghi "không nhận" (không "phiếu trả")
#   A4 trang không lỗi; sổ cân, 0 ô âm (harness/ledger)
#   A5 [PH1112C-LS-GOP 2026-12-11] Kho tự sửa đạt 2 chiếc lỗi đó + "Đạt → giao đến" Gia công (form thật qua POST /harness/lsgop) → Lịch sử phiếu hiện 1 THẺ:
#      thẻ phiếu Kho → Gia công 2 có khối "Cùng lần lưu: Kết quả sửa #…" (+ nút Huỷ Kết quả sửa), không còn thẻ "Kết quả sửa" rời (mockup D6: 1 dòng);
#      lọc theo mã vụ vẫn thấy thẻ đó (rà độc lập T1)
#   B  [PH1112D-TU-SUA-MOI 2026-12-12] Gia công giao HTSP 10, HTSP nhận 8 + lỗi 2 (POST /harness/tumoi-seed) → form thật: Gia công "Sửa tại bộ phận mình" đạt 2 →
#      "Sửa đạt → giao đến" HTSP ô Hàng mới (mockup PH1112_TuSua cách B, chữ "Sẽ ghi" đúng mockup) → DB @TOT + phiếu Hàng mới → HTSP nhận → số bảng như mockup.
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
        # [TON-HANGLOI 12/12] khách 12/12 (TH3 cột L): Kho Tồn 3 trông như hàng tốt → dưới Tồn ghi "hàng lỗi 3"
        import re as _re
        tk = [_re.sub(r"\s+", " ", (await x.inner_text())).strip() for x in await row(pg, po).locator("td.gn-num").all()]
        ok(len(tk) >= 10 and tk[9].startswith("3") and "hàng lỗi 3" in tk[9], "A30 [TON-HANGLOI] ô Tồn Kho '3 · hàng lỗi 3' (không trông như 3 hàng tốt)", tk[:12])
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
        print("[B] [PH1112D-TU-SUA-MOI] Gia công giao HTSP 10, HTSP nhận 8 + lỗi 2 (không nhận) → form thật: Gia công Sửa đạt 2 → giao đến HTSP ô Hàng mới (mockup PH1112_TuSua cách B)")
        try:
            sd = post("/harness/tumoi-seed"); vb = sd["vu"]
            d0 = get("/harness/tumoi")
            ok(d0["gc"]["loiGiu"] == 2 and d0["htsp"]["chuaLam"] == 8 and not [t for t in d0["txs"] if t["purpose"] == "NG_RETURN"], "B0 dựng: Gia công giữ 2 lỗi (HTSP không nhận, không phiếu trả) · HTSP Chưa làm 8", d0)
            await pg.goto(BASE + "/handover"); await pg.wait_for_timeout(4000)
            await row(pg, "PO-TUMOI").locator("button:has-text('Giao')").click(); await pg.wait_for_timeout(1500)
            m = modal(pg)
            await m.locator("select").first.select_option(label="Gia công"); await pg.wait_for_timeout(900)
            await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(800)
            rows = [(await x.inner_text()).replace("\n", " ").strip() for x in await m.locator("button.gn-cellbtn").all()]
            await m.locator("button.gn-cellbtn", has_text="Đang giữ ở ô Hàng lỗi — VL").filter(has_text="có 2").first.click(); await pg.wait_for_timeout(900)
            await m.locator("button.gn-cellbtn", has_text="Sửa tại bộ phận mình / XXN KH").first.click(); await pg.wait_for_timeout(800)
            x = m.locator("input[type=number]").nth(0); await x.fill("2"); await x.dispatch_event("change"); await pg.wait_for_timeout(700)
            t = await m.inner_text()
            sel = m.locator("select:has(option:text-is('Chưa giao — để ở Đã làm chưa giao'))").first
            opts = [(await o.inner_text()).strip() for o in await sel.locator("option").all()] if await sel.count() else []
            cur = (await sel.evaluate("s => s.options[s.selectedIndex].text")).strip() if await sel.count() else None
            ok(cur == "HTSP" and "HTSP" in opts and not any("(nơi báo lỗi)" in o for o in opts) and "Gia công" not in opts and "Kho" not in opts,
               "B1 ô \"Sửa đạt → giao đến\" mặc định HTSP (không ghi \"nơi báo lỗi\"), không có bộ phận đứng trước (Hàng mới không giao ngược), có \"Chưa giao — để ở Đã làm chưa giao\"", {"cur": cur, "opts": opts, "rows": rows})
            ok("Sửa đạt → giao đến" in t and "Hàng mới" in t and "Sẽ ghi: sửa đạt 2 + phiếu Gia công → HTSP, ô Hàng mới 2 (HTSP chưa từng nhận 2 chiếc này)" in t and "HTSP chưa từng nhận chiếc này" in t,
               "B2 chữ đúng mockup: vào ô Hàng mới · \"Sẽ ghi: sửa đạt 2 + phiếu Gia công → HTSP, ô Hàng mới 2 (HTSP chưa từng nhận 2 chiếc này)\"", t[-900:])
            sent = await m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')").is_enabled()
            if sent: await m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')").click(); await pg.wait_for_timeout(2500)
            d1 = get("/harness/tumoi")
            nt = [x for x in d1["txs"] if x not in d0["txs"]]; nk = [x for x in d1["reps"] if x not in d0["reps"]]
            ok(sent and len(nt) == 1 and nt[0]["purpose"] == "NEW" and nt[0]["fromGroupCode"] == "GC" and nt[0]["toGroupCode"] == "HTSP" and nt[0]["fromCell"] == "MOI" and nt[0]["toCell"] == "MOI"
               and float(nt[0]["qtyIssued"]) == 2 and nt[0]["ngCaseId"] is None and len(nk) == 1 and nk[0]["toNC"] == "@TOT" and float(nk[0]["qtyPass"]) == 2,
               "B3 DB: Kết quả sửa Gia công đạt 2 (dấu @TOT) + phiếu Hàng mới Gia công → HTSP 2 (không mang vụ) — 1 lần lưu", {"tx": nt, "kq": nk})
            g = d1["gc"]
            ok(g["hienGiaoLoi"] == 0 and g["hienNhanLoiXl"] == 0 and g["loiGiu"] == 0 and g["xlGiu"] == 0 and g["conGiao"] == 0 and d1["htsp"]["choNhan"] == 2 and d1["balanced"] and d1["neg"] == 0,
               "B4 Gia công: Giao · Hàng lỗi 0 · Nhận · Hàng lỗi đã xử lý 0 · không giữ gì · HTSP chờ nhận 2 · sổ cân, 0 ô âm", d1)
            while await pg.locator(".mes-modal").count():
                await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)
            await pg.reload(); await pg.wait_for_timeout(4000)
            await row(pg, "PO-TUMOI").locator("button:has-text('Nhận')").first.click(); await pg.wait_for_timeout(1500)
            m = modal(pg)
            if await m.locator("select").count():
                await m.locator("select").first.select_option(label="HTSP"); await pg.wait_for_timeout(1500)
            t = await m.inner_text()
            ok("Từ Gia công" in t and "Hàng mới" in t and "Hàng lỗi đã xử lý" not in t, "B5 thẻ chờ nhận ở HTSP: từ Gia công, ô Hàng mới (không phải Hàng lỗi đã xử lý)", t[:900])
            okq = m.locator("input.border-success")
            if await okq.count() == 0:
                await m.locator("text=Từ Gia công").first.click(); await pg.wait_for_timeout(1000)
            await okq.first.fill("2"); await okq.first.dispatch_event("change"); await pg.wait_for_timeout(400)
            await m.locator("button.btn-success:has-text('Xác nhận')").first.click(); await pg.wait_for_timeout(2500)
            d2 = get("/harness/tumoi"); g = d2["gc"]; h = d2["htsp"]
            ok(g["hienGiaoMoi"] == 10 and g["hienGiaoLoi"] == 0 and g["hienNhanLoiXl"] == 0 and g["ton"] == 0 and h["hienNhanMoi"] == 10 and h["hienNhanLoiXl"] == 0 and h["chuaLam"] == 10 and h["ton"] == 10
               and d2["balanced"] and d2["neg"] == 0,
               "B6 mockup cách B sau khi HTSP nhận: Gia công Giao · Hàng mới 10 · Giao · Hàng lỗi 0 · Nhận · Hàng lỗi đã xử lý 0 · Tồn 0; HTSP Nhận · Hàng mới 10 · Nhận · Hàng lỗi đã xử lý 0 · Chưa làm 10 · Tồn 10", d2)
            while await pg.locator(".mes-modal").count():
                await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)
        except Exception as e:
            ok(False, "B! lỗi bấm / bản này không có bước B (endpoint /harness/tumoi-seed)", e)
        ok(not errs, "A4 trang không lỗi", errs)
    print(f"\nKẾT QUẢ {OUT}: " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))

asyncio.run(main())

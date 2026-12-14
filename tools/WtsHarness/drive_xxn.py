# [XXN-KH-SCEN 2026-12-13] Bấm trang Giao nhận thật (harness EF giả) — gói XXN: mục "Xin xác nhận KH (XXN)" tách khỏi nút Sửa, mã vụ "chờ XXN", KCS bấm Kết quả XXN.
#   Đáp án = mockup Câu hỏi 8 (bản sửa 13/12 — khách chốt 8.2 / 8.3 / 8.4 = A 12/12 20:09; 8.1 nhánh a chờ khách tích lại → 3a xám):
#   K  (b.1, PA A) PO-XXNK: KCS báo lỗi 1, KCS giữ → form: 7 nút (nút Sửa đổi tên "Sửa tại bộ phận mình", nút thứ 7 "Xin xác nhận KH (XXN)" viền cam)
#      → mục XXN: 1 OK / 2 NG bấm được, 3a xám (chờ 8.1), 3b xám (KCS) → chọn 1 OK → Kết quả sửa loại XXN, chiếc về Chưa kiểm KCS
#   B  (b.2) PO-XXNB: Gia công làm xong NC01, phát hiện lỗi 1 → mục XXN 3b (loại lỗi + ghi chú "người KCS đánh giá") → chiếc làm tiếp NC02 như hàng mới, vụ chờ XXN 1
#      → Gia công làm xong, giao KCS (POST /harness/xxn-kcs) → bảng: dưới Tồn KCS "chờ XXN 1 (VL…)" + nút "Kết quả XXN"
#      → modal: NG · Chưa kiểm · 1 → chiếc thành hàng lỗi ở KCS (cùng mã vụ) → Lịch sử: thẻ "Kết quả XXN #…" + huỷ → về chờ XXN 1 → OK 1 → hết nút.
# Chạy: python3 drive_xxn.py <port> <nhãn>   (rundrv.sh /tmp/h 5131 drive_xxn.py new)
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
    print(("  ĐẠT  " if cond else "  SAI  ") + name + (("\n         → " + str(info)[:900]) if info not in (None, "") and not cond else ""))
def modal(pg): return pg.locator(".mes-modal").last
def row(pg, po): return pg.locator("tr", has_text=po).first
def st(po): return get("/harness/xxn?po=" + po)

async def close_all(pg):
    while await pg.locator(".mes-modal").count():
        await modal(pg).locator(".mes-modal-footer button.btn-secondary").first.click(); await pg.wait_for_timeout(600)

async def open_form(pg, po, group):
    await row(pg, po).locator("button:has-text('Giao')").first.click(); await pg.wait_for_timeout(1500)
    m = modal(pg)
    if await m.locator("select").count():
        await m.locator("select").first.select_option(label=group); await pg.wait_for_timeout(900)
    return m

async def btns7(m):
    out = []
    for x in await m.locator("div.row.g-1 button.gn-cellbtn").all():
        out.append(((await x.inner_text()).strip(), await x.is_disabled(), (await x.get_attribute("class")) or ""))
    return out

async def xxn_opts(m):
    box = m.locator("div.border-warning", has_text="Kết quả xin xác nhận khách hàng")
    out = []
    for x in await box.locator("button.gn-cellbtn").all():
        out.append(((await x.inner_text()).strip(), await x.is_disabled()))
    return out

async def main():
    s0 = post("/harness/xxn-seed")
    errs = []
    async with async_playwright() as p:
        b = await p.chromium.launch()
        pg = await (await b.new_context()).new_page(); await pg.set_viewport_size({"width": 1900, "height": 1200})
        pg.on("pageerror", lambda e: errs.append(str(e)))
        await pg.goto(BASE + "/login"); await pg.fill("#username", "admin"); await pg.fill("#password", "admin123")
        await pg.click("button[type=submit]"); await pg.wait_for_load_state("networkidle")
        await pg.goto(BASE + "/handover"); await pg.wait_for_timeout(5000)

        print("[K] (b.1 — 8.2 A) KCS giữ chiếc lỗi → mục XXN chọn 1 · OK")
        k0 = st("PO-XXNK")
        ok(k0["kcs"]["loiGiu"] == 1 and k0["kcs"]["chuaLam"] == 9 and len(k0["cases"]) == 1, "K0 dựng: KCS giữ 1 chiếc lỗi (Chưa kiểm 9)", k0)
        m = await open_form(pg, "PO-XXNK", "KCS")
        await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(700)
        await m.locator("button.gn-cellbtn", has_text="Đang giữ ở ô Hàng lỗi").first.click(); await pg.wait_for_timeout(800)
        bs = await btns7(m)
        ok(len(bs) == 7 and bs[0][0] == "Sửa tại bộ phận mình" and bs[6][0] == "Xin xác nhận KH (XXN)" and not bs[6][1] and "border-warning" in bs[6][2],
           "K1 mockup Câu hỏi 8: 7 nút — \"Sửa tại bộ phận mình\" (bỏ \"/ XXN KH\") + nút thứ 7 \"Xin xác nhận KH (XXN)\" viền cam, bấm được", bs)
        ok("7 nút giống nhau ở mọi bộ phận" in await m.inner_text(), "K2 chữ bước 3: 7 nút")
        await m.locator("div.row.g-1 button.gn-cellbtn", has_text="Xin xác nhận KH (XXN)").click(); await pg.wait_for_timeout(800)
        o = await xxn_opts(m)
        ok(len(o) == 4 and o[0][0].startswith("1 · OK") and not o[0][1] and o[1][0].startswith("2 · NG") and not o[1][1]
           and o[2][0].startswith("3a") and o[2][1] and "Gia công / HTSP" in o[2][0] and o[3][0].startswith("3b") and o[3][1] and "Gia công / HTSP" in o[3][0],
           "K3 mục XXN: 1 OK / 2 NG bấm được · 3a / 3b xám ở KCS (chỉ Gia công / HTSP — KCS chọn 1 / 2 ngay) [XXN-3A]", o)
        t = await m.inner_text()
        ok("không cần ghi giờ" in t, "K4 chữ: chiếc XXN không cần ghi giờ ở \"Việc không ra sản phẩm\"", t[-600:])
        okb = m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')")
        ok(await okb.is_disabled() and "Chọn kết quả xin xác nhận" in await m.inner_text(), "K5 chưa chọn lựa chọn: nút Xác nhận khoá, ghi rõ còn thiếu")
        await m.locator("button.gn-cellbtn", has_text="1 · OK").click(); await pg.wait_for_timeout(700)
        t = await m.inner_text()
        ok("Sẽ ghi: XXN KH — khách OK 1" in t and not await okb.is_disabled(), "K6 chọn 1 OK: \"Sẽ ghi: XXN KH — khách OK 1 …\", Xác nhận bấm được", t[-500:])
        await okb.click(); await pg.wait_for_timeout(2500)
        k1 = st("PO-XXNK")
        rp = [r for r in k1["reps"] if not r["isVoided"]]
        ok(len(rp) == 1 and rp[0]["kind"] == "XXN" and float(rp[0]["qtyPass"]) == 1 and rp[0]["sourceCell"] == "LOI", "K7 DB: Kết quả sửa loại XXN 1 (ô Hàng lỗi)", k1["reps"])
        ok(k1["kcs"]["loiGiu"] == 0 and k1["kcs"]["chuaLam"] == 10 and k1["balanced"] and k1["neg"] == 0 and k1["cases"][0]["lech"] == 0,
           "K8 sổ: KCS ô Hàng lỗi 0, Chưa kiểm 10 (đi như sửa đạt ở nơi phát hiện), PO cân, vụ cân", k1)
        await close_all(pg)

        print("[B] (b.2) Gia công phát hiện lỗi sau NC01 → mục XXN 3b → KCS cuối công đoạn: Kết quả XXN")
        await pg.reload(); await pg.wait_for_timeout(4000)
        m = await open_form(pg, "PO-XXNB", "Gia công")
        await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(700)
        await m.locator("button.gn-cellbtn", has_text="NC02").first.click(); await pg.wait_for_timeout(800)
        await m.locator("div.row.g-1 button.gn-cellbtn", has_text="Xin xác nhận KH (XXN)").click(); await pg.wait_for_timeout(800)
        o = await xxn_opts(m)
        ok(len(o) == 4 and not o[3][1] and not o[2][1], "B1 Gia công, lỗi mới mình phát hiện: 3a (a.2) + 3b bấm được", o)
        await m.locator("button.gn-cellbtn", has_text="3b · XXN sau gia công").click(); await pg.wait_for_timeout(700)
        q = m.locator("input[type=number]").first; await q.fill("1"); await q.dispatch_event("change"); await pg.wait_for_timeout(500)
        cat = m.locator("input[list^='ngcat_']")
        if await cat.count():
            opts = await pg.evaluate("() => Array.from(document.querySelectorAll('datalist[id^=ngcat_] option')).map(o => o.value)")
            if opts: await cat.first.fill(opts[0]); await cat.first.dispatch_event("change"); await pg.wait_for_timeout(600)
        notes = m.locator("input[maxlength='500']").last
        await notes.fill("KCS anh B cho làm tiếp"); await notes.dispatch_event("change"); await pg.wait_for_timeout(400)
        t = await m.inner_text()
        ok("XXN KH sau gia công 1 chiếc" in t and "chờ XXN" in t, "B2 \"Sẽ ghi: báo hàng lỗi … + XXN KH sau gia công 1 chiếc … chờ XXN\"", t[-600:])
        okb = m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')")
        await okb.click(); await pg.wait_for_timeout(2500)
        b1 = st("PO-XXNB")
        rp = [r for r in b1["reps"] if not r["isVoided"]]
        cs = b1["cases"][0] if b1["cases"] else {}
        ok(b1["reports"] == 1 and len(rp) == 1 and rp[0]["kind"] == "XXNCHO" and float(rp[0]["qtyPass"]) == 1 and rp[0]["notes"] == "KCS anh B cho làm tiếp",
           "B3 DB: báo lỗi 1 (mã vụ mới) + Kết quả sửa loại XXNCHO 1, ghi chú người KCS đánh giá", b1)
        ok(cs.get("choXxn") == 1 and cs.get("held") == 0 and b1["gc"]["nc02"] == 10 and b1["gc"]["loiGiu"] == 0 and b1["balanced"] and b1["neg"] == 0,
           "B4 sổ: vụ chờ XXN 1, không ai giữ; Gia công NC02 vẫn chờ làm 10 (chiếc lỗi làm tiếp như hàng mới)", b1)
        await close_all(pg)
        # [XXN-VITRI 2026-12-14] khách 14/12 ô 4: "chờ XXN" hiện ở bộ phận đang giữ chiếc (Gia công), Tồn KCS chỉ còn "XXN còn ở Gia công 1" + nút Kết quả XXN
        await pg.reload(); await pg.wait_for_timeout(4500)
        tds = await pg.evaluate("""(po) => { const tr = Array.from(document.querySelectorAll('tr')).find(r => r.innerText.includes(po)); if (!tr) return [];
            return Array.from(tr.querySelectorAll('td')).map(td => td.innerText).filter(x => x.includes('chờ XXN') || x.includes('Kết quả XXN') || x.includes('XXN còn ở')); }""", "PO-XXNB")
        no0 = cs.get("no", "?")
        ok(len(tds) == 2 and f"chờ XXN 1 ({no0})" in tds[0] and "Kết quả XXN" not in tds[0] and "XXN còn ở Gia công 1" in tds[1] and "Kết quả XXN" in tds[1] and "chờ XXN 1" not in tds[1],
           "B4b [XXN-VITRI] bảng: \"chờ XXN 1 (VL…)\" dưới Tồn Gia công (chiếc đang ở Gia công); Tồn KCS: \"XXN còn ở Gia công 1\" + nút Kết quả XXN", tds)
        kk = post("/harness/xxn-kcs")
        ok(kk["ok"], "B5 dựng: Gia công làm xong NC02 / NC03, giao KCS 10, KCS nhận", kk)
        await pg.reload(); await pg.wait_for_timeout(4500)
        rt = await row(pg, "PO-XXNB").inner_text()
        no = cs.get("no", "?")
        ok(f"chờ XXN 1 ({no})" in rt and "Kết quả XXN" in rt, "B6 bảng: dưới Tồn KCS \"chờ XXN 1 (VL…)\" + nút \"Kết quả XXN\"", rt[-700:])
        tds2 = await pg.evaluate("""(po) => { const tr = Array.from(document.querySelectorAll('tr')).find(r => r.innerText.includes(po)); if (!tr) return [];
            return Array.from(tr.querySelectorAll('td')).map(td => td.innerText).filter(x => x.includes('chờ XXN') || x.includes('Kết quả XXN') || x.includes('XXN còn ở')); }""", "PO-XXNB")
        ok(len(tds2) == 1 and f"chờ XXN 1 ({no})" in tds2[0] and "Kết quả XXN" in tds2[0] and "XXN còn ở" not in tds2[0], "B6b [XXN-VITRI] tới KCS: dòng chờ XXN + nút cùng ô Tồn KCS", tds2)
        rk = await row(pg, "PO-XXNK").inner_text()
        ok("chờ XXN" not in rk and "Kết quả XXN" not in rk, "B7 PO không có chiếc chờ XXN: không hiện dòng / nút", rk[-400:])
        await row(pg, "PO-XXNB").locator("button:has-text('Kết quả XXN')").click(); await pg.wait_for_timeout(1500)
        m = modal(pg)
        t = await m.inner_text()
        ok("Kết quả xin xác nhận khách hàng (XXN)" in t and f"{no}" in t and "chờ XXN 1" in t, "B8 modal Kết quả XXN: mã vụ chờ XXN 1 chọn sẵn", t[:600])
        await m.locator("button.gn-cellbtn:has(div.fw-semibold:text-is('NG'))").first.click(); await pg.wait_for_timeout(600)
        await m.locator("button.gn-cellbtn", has_text="Chưa kiểm — có").first.click(); await pg.wait_for_timeout(600)
        t = await m.inner_text()
        ok("tối đa 1" in t and "Sẽ ghi: Kết quả XXN — khách NG 1" in t and "Trả khách" in t, "B9 NG · Chưa kiểm: tối đa 1, \"Sẽ ghi …\" chỉ đường Trả khách (xin phôi)", t[-600:])
        await m.locator(".mes-modal-footer button.btn-primary:has-text('Lưu')").click(); await pg.wait_for_timeout(2500)
        b2 = st("PO-XXNB")
        x2 = [x for x in b2["xxns"] if not x["isVoided"]]
        cs2 = b2["cases"][0]
        ok(len(x2) == 1 and x2[0]["kind"] == "NG" and x2[0]["sourceCell"] == "CHUA" and float(x2[0]["qty"]) == 1, "B10 DB: Kết quả XXN NG 1 (Chưa kiểm)", b2["xxns"])
        ok(b2["kcs"]["loiGiu"] == 1 and b2["kcs"]["chuaLam"] == 9 and cs2["kcsLoi"] == 1 and cs2["choXxn"] == 0 and cs2["sinh"] == 1 and b2["balanced"] and b2["neg"] == 0,
           "B11 8.3 A: chiếc thành hàng lỗi ở KCS (cùng mã vụ, không sinh vụ mới) — KCS ô Hàng lỗi 1, Chưa kiểm 9", b2)
        ok(await pg.locator(".mes-modal").count() == 0, "B12 lưu xong đóng modal")
        await pg.wait_for_timeout(1500)
        rt = await row(pg, "PO-XXNB").inner_text()
        ok("Kết quả XXN" not in rt and "hàng lỗi 1" in rt, "B13 bảng: hết nút Kết quả XXN; dưới Tồn KCS \"hàng lỗi 1\"", rt[-600:])

        print("[H] Lịch sử: thẻ Kết quả XXN + Kết quả sửa XXN KH; huỷ → về chờ XXN; rồi OK")
        await row(pg, "PO-XXNB").locator("button[title='Lịch sử phiếu']").first.click(); await pg.wait_for_timeout(2000)
        lt = await modal(pg).inner_text()
        ok("Kết quả XXN #" in lt and "KCS · XXN KH NG" in lt and "XXN KH sau gia công" in lt and "XXN KH" in lt,
           "H1 Lịch sử: thẻ \"Kết quả XXN #… · KCS · XXN KH NG\" + Kết quả sửa ghi \"XXN KH sau gia công\"", lt[:1500])
        await modal(pg).locator("button:has-text('Huỷ Kết quả XXN')").first.click(); await pg.wait_for_timeout(1000)
        vm = modal(pg)
        vt = await vm.inner_text()
        ok("Huỷ Kết quả XXN" in vt and "chờ XXN" in vt, "H2 hộp huỷ: tiêu đề + chữ \"chiếc về lại chờ XXN\"", vt[:500])
        await vm.locator("input[placeholder^='Nhập lý do']").fill("bấm nhầm"); await vm.locator("input[placeholder^='Nhập lý do']").dispatch_event("change"); await pg.wait_for_timeout(300)
        await vm.locator(".mes-modal-footer button.btn-danger").click(); await pg.wait_for_timeout(2500)
        b3 = st("PO-XXNB")
        ok(all(x["isVoided"] for x in b3["xxns"]) and b3["cases"][0]["choXxn"] == 1 and b3["kcs"]["loiGiu"] == 0 and b3["kcs"]["chuaLam"] == 10,
           "H3 huỷ xong: Kết quả XXN đã huỷ, vụ chờ XXN 1, KCS về Chưa kiểm 10", b3)
        await close_all(pg)
        await pg.reload(); await pg.wait_for_timeout(4500)
        await row(pg, "PO-XXNB").locator("button:has-text('Kết quả XXN')").click(); await pg.wait_for_timeout(1500)
        m = modal(pg)
        await m.locator("button.gn-cellbtn:has(div.fw-semibold:text-is('OK'))").first.click(); await pg.wait_for_timeout(600)
        await m.locator(".mes-modal-footer button.btn-primary:has-text('Lưu')").click(); await pg.wait_for_timeout(2500)
        b4 = st("PO-XXNB")
        x4 = [x for x in b4["xxns"] if not x["isVoided"]]
        ok(len(x4) == 1 and x4[0]["kind"] == "OK" and b4["cases"][0]["choXxn"] == 0 and b4["cases"][0]["xxnOk"] == 1 and b4["kcs"]["chuaLam"] == 10 and b4["kcs"]["loiGiu"] == 0,
           "H4 OK: khép mã vụ (chờ XXN 0), không đổi số KCS", b4)
        await pg.wait_for_timeout(1200)
        rt = await row(pg, "PO-XXNB").inner_text()
        ok("chờ XXN" not in rt and "Kết quả XXN" not in rt, "H5 bảng: hết dòng chờ XXN / nút", rt[-500:])

        print("[A] (a.1 — khách 13/12 14:36) KCS báo lỗi 2, gửi Gia công sửa → Gia công 3a \"Sửa xong — chờ XXN\" → tự trả KCS ô \"Hàng sửa trả về chưa đạt\" → KCS XXN")
        await close_all(pg)
        await pg.reload(); await pg.wait_for_timeout(4500)
        a0 = st("PO-XXNA")
        va = a0["cases"][0] if a0["cases"] else {}
        ok(va.get("gcSua") == 2 and a0["balanced"], "A0 dựng: Gia công giữ 2 chiếc ở ô Hàng sửa (KCS gửi sửa)", a0)
        m = await open_form(pg, "PO-XXNA", "Gia công")
        await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(700)
        await m.locator("button.gn-cellbtn", has_text="Hàng sửa").first.click(); await pg.wait_for_timeout(800)
        await m.locator("div.row.g-1 button.gn-cellbtn", has_text="Xin xác nhận KH (XXN)").click(); await pg.wait_for_timeout(800)
        o = await xxn_opts(m)
        ok(len(o) == 4 and not o[2][1] and "nơi báo lỗi" in o[2][0] and "Hàng sửa trả về chưa đạt" in o[2][0] and o[3][1],
           "A1 ô Hàng sửa: 3a bấm được (chữ: tự trả KCS nơi báo lỗi, ô Hàng sửa trả về chưa đạt), 3b xám", o)
        await m.locator("button.gn-cellbtn", has_text="3a · Sửa xong rồi XXN").click(); await pg.wait_for_timeout(700)
        q = m.locator("input[type=number]").first; await q.fill("1"); await q.dispatch_event("change"); await pg.wait_for_timeout(500)
        t = await m.inner_text()
        ok("phần mềm tự trả KCS (nơi báo lỗi)" in t and "Sẽ ghi: Sửa xong — chờ XXN 1 chiếc + phiếu phần mềm tự trả KCS" in t and "ghi giờ sửa" in t,
           "A2 khung cam đích + \"Sẽ ghi: Sửa xong — chờ XXN 1 chiếc + phiếu tự trả KCS …\" + nhắc ghi giờ sửa", t[-900:])
        okb = m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')")
        await okb.click(); await pg.wait_for_timeout(2500)
        a1 = st("PO-XXNA")
        rp = [r for r in a1["reps"] if not r["isVoided"]]
        tv = [x for x in a1["txs"] if x["toCell"] == "LOIV" and not x["isVoided"]]
        c1 = a1["cases"][0]
        ok(len(rp) == 1 and rp[0]["kind"] == "SUACHO" and rp[0]["sourceCell"] == "SUA" and float(rp[0]["qtyFail"]) == 1 and float(rp[0]["qtyPass"]) == 0
           and len(tv) == 1 and tv[0]["fromGroupCode"] == "GC" and tv[0]["toGroupCode"] == "KCS" and float(tv[0]["qtyIssued"]) == 1,
           "A3 DB: Kết quả sửa SUACHO (ô Hàng sửa, 1 ở cột chưa đạt) + phiếu tự trả Gia công → KCS ô LOIV 1", a1)
        ok(c1["gcSua"] == 1 and c1["transit"] == 1 and c1["daXuLy"] == 0 and c1["choXxn"] == 0 and a1["balanced"] and a1["neg"] == 0,
           "A4 sổ: Gia công còn 1 ô Hàng sửa, 1 đang chuyển về KCS, không Đã xử lý", a1)
        await close_all(pg)
        rr = post("/harness/xxn-a1recv")
        await pg.reload(); await pg.wait_for_timeout(4500)
        a2 = st("PO-XXNA")
        rt = await row(pg, "PO-XXNA").inner_text()
        ok(rr["ok"] and a2["kcs"]["nhanLoiVe"] == 1 and a2["cases"][0]["kcsLoi"] == 1 and f"sửa xong, chờ XXN 1 ({va.get('no','?')})" in rt,
           "A5 KCS nhận: ô Hàng lỗi 1, cột Hàng sửa trả về chưa đạt 1; dưới Tồn KCS \"sửa xong, chờ XXN 1 (VL…)\"", str(rr) + " | " + rt[-700:])
        await row(pg, "PO-XXNA").locator("button[title='Lịch sử phiếu']").first.click(); await pg.wait_for_timeout(2000)
        lt = await modal(pg).inner_text()
        ok("Sửa xong — chờ XXN, trả nơi báo lỗi" in lt and "Sửa chưa đạt — trả nơi làm lỗi" not in lt, "A6 Lịch sử: phiếu tự trả ghi \"Sửa xong — chờ XXN, trả nơi báo lỗi\"", lt[:1500])
        await close_all(pg)
        m = await open_form(pg, "PO-XXNA", "KCS")
        await m.locator("button.gn-cellbtn", has_text="Hàng lỗi").first.click(); await pg.wait_for_timeout(700)
        cb = m.locator("button.gn-cellbtn", has_text="Đang giữ ở ô Hàng lỗi").first
        ct = await cb.inner_text()
        ok("sửa xong, chờ XXN 1" in ct, "A7 form KCS bước 2: vụ ghi \"sửa xong, chờ XXN 1\"", ct)
        await cb.click(); await pg.wait_for_timeout(800)
        await m.locator("div.row.g-1 button.gn-cellbtn", has_text="Xin xác nhận KH (XXN)").click(); await pg.wait_for_timeout(800)
        await m.locator("button.gn-cellbtn", has_text="1 · OK").click(); await pg.wait_for_timeout(700)
        q = m.locator("input[type=number]").first; await q.fill("1"); await q.dispatch_event("change"); await pg.wait_for_timeout(500)
        await m.locator(".mes-modal-footer button.btn-primary:has-text('Xác nhận')").click(); await pg.wait_for_timeout(2500)
        a3 = st("PO-XXNA")
        ok(a3["cases"][0]["kcsLoi"] == 0 and a3["cases"][0]["daXuLy"] == 1 and a3["kcs"]["loiGiu"] == 0 and a3["balanced"] and a3["neg"] == 0,
           "A8 KCS 1 · OK: chiếc thành hàng đã xử lý ở KCS, ô Hàng lỗi 0", a3)
        await close_all(pg)
        await pg.reload(); await pg.wait_for_timeout(4000)
        rt = await row(pg, "PO-XXNA").inner_text()
        ok("sửa xong, chờ XXN" not in rt, "A9 bảng: hết dòng \"sửa xong, chờ XXN\"", rt[-500:])

        ok(not errs, "Trang không lỗi JS", errs[:3])
        await b.close()
    print()
    print("KẾT QUẢ: " + ("ĐẠT hết" if fails == 0 else f"{fails} SAI"))

asyncio.run(main())

"""Uses the built app the way a shop does and reports what happened (Windows only).

    python scripts/app-drive/drive.py --exe <VietnamNest.exe> --out drive-shots [scenario ...]

Each scenario starts the app with an empty data folder of its own. The pictures, every text that was on
screen, the actions and the times go to the output folder; the exit code is 1 when a scenario failed.
The scenario het-han needs an app built with a public key, and a key that fits it in DRIVE_LICENSE_KEY.
"""

import argparse
import json
import os
import re
import shutil
import sys
import tempfile
import time
import traceback
from datetime import date, timedelta
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import customer_files  # noqa: E402
import english  # noqa: E402
from screen import AppUnderTest, DriveError, browser_is_open, close_readers, set_scale, set_screen  # noqa: E402

SCENARIOS = {}
ENGLISH = english.english_words()
MAIN = r"^VietnamNest$"


def scenario(function):
    SCENARIOS[function.__name__.replace("_", "-")] = function
    return function


class Stage:
    """Starts apps for one scenario and closes what is left."""

    def __init__(self, exe, shots, name):
        self.exe, self.shots, self.name = exe, shots, name
        self.home = Path(tempfile.mkdtemp(prefix=f"drive-{name}-"))
        self.apps, self.notes = [], []

    def start(self, home="a", **kwargs):
        app = AppUnderTest(self.exe, self.home / home, self.shots, self.name, **kwargs)
        self.apps.append(app)
        app.wait("mở app", lambda: [w for w in app.windows() if re.search(MAIN, w.window_text())], timeout=60)
        return app

    def note(self, text):
        print(f"    {text}", flush=True)
        self.notes.append(text)


def type_sign(app, text, line=1):
    app.write(f"Chữ dòng {line}", text)


def wait_price(app):
    app.wait("tính giá", lambda: app.has(re.compile("^Tổng [1-9]"), kind=None), timeout=30)
    app.find("Xếp tấm")


def lay_out(app, timeout=120):
    app.click("Xếp tấm")
    app.wait("xếp tấm", lambda: app.has("Lưu và in báo giá", enabled=True), timeout=timeout)


def save_and_print(app):
    app.click("Lưu và in báo giá")
    folder = app.data / "ban-in"
    return app.wait("ra PDF báo giá", lambda: list(folder.rglob("*Báo giá*.pdf")), timeout=30)[0]


@scenario
def nhanh(stage):
    """D1: from opening the app to the PDF of a sign with ten letters."""
    app = stage.start()
    app.click("Làm biển chữ nổi")
    type_sign(app, "CÀ PHÊ MINH ANH")
    wait_price(app)
    lay_out(app)
    pdf = save_and_print(app)
    stage.note(f"{len(app.actions)} thao tác, {time.perf_counter() - app.started:.1f} s từ lúc mở app, {pdf.name}")
    app.shot("bao-gia-mo-ra", settle=4)
    close_readers()
    app.shot("sau-bao-gia")
    if len(app.actions) > 8:
        raise DriveError(f"{len(app.actions)} actions, more than 8")


@scenario
def bien(stage):
    """The whole way of a sign order, and the next order on its leftover."""
    app = stage.start()
    app.shot("1-lan-dau")
    app.click("Điền thông tin")
    app.write("Tên xưởng", "Quảng cáo Minh Anh")
    app.write("Địa chỉ", "12 Ngõ 5 Trần Duy Hưng, Hà Nội")
    app.write("Điện thoại, Zalo", "0912 345 678")
    app.shot("2-thong-tin")
    app.click("Lưu thông tin")
    app.click("Làm biển")
    app.write("Tên khách", "Chị Hoa")
    type_sign(app, "TRÀ SỮA NGỌC ÁNH")
    wait_price(app)
    app.shot("3-go-ten")
    lay_out(app)
    app.shot("4-xep-tam")
    save_and_print(app)
    time.sleep(3)
    close_readers()
    app.shot("5-da-luu")
    app.click("Xuất file cắt")
    app.window("Xuất file cắt")
    app.shot("6-xuat-file")
    app.click("Xuất file")
    app.wait("ghi file", lambda: app.has(re.compile("^(Xong|Ghi đè)$")))
    app.shot("7-da-xuat")
    app.click("Xong")
    written = [path for path in (app.data / "file-cat").rglob("*") if path.is_file()]
    stage.note(f"{len(written)} file cắt: {', '.join(sorted(path.name for path in written))}")
    app.click("Đã cắt xong")
    app.window("Đã cắt xong")
    app.shot("8-da-cat")
    dialog = app.window("Đã cắt xong")
    app.click("Đã cắt xong", inside=dialog)
    app.shot("9-sau-cat", settle=1)
    app.click("Kho tấm thừa")
    app.shot("10-kho", settle=1.5)
    app.click("Làm biển")
    app.click("Làm biển mới") if app.has("Làm biển mới") else app.click("Đơn mới")
    type_sign(app, "AN")
    wait_price(app)
    lay_out(app)
    app.shot("11-don-sau")
    save_and_print(app)
    time.sleep(2)
    close_readers()
    orders = app.orders()
    used = [sheet["Stock"].get("OffcutId") for plan in orders[-1]["CutPlans"] for sheet in plan["Sheets"]]
    stage.note(f"đơn sau dùng tấm: {used}")
    if not any(used):
        raise DriveError("the next order did not use a leftover")
    app.click("Đơn hàng")
    app.shot("12-don-hang", settle=1.5)
    stage.note(f"{len(app.actions)} thao tác cả luồng, handle {app.handles()}, {app.memory_mb()} MB")


@scenario
def laser(stage):
    """Files through the file window, looked at, repaired, laid out, printed, written for the machine."""
    files = customer_files.write(stage.home / "khach gui")
    app = stage.start()
    app.click("Báo giá cắt laser")
    app.click("Chọn file")
    app.choose_files("Chọn file khách gửi", sorted(files.iterdir()))
    app.wait("đọc file", lambda: app.has(NEXT_LASER, enabled=True))
    app.shot("1-da-doc", settle=1)
    app.click("Tới dòng còn thiếu")
    app.pick("Vật liệu", "Thép SS400")
    app.pick("Độ dày", re.compile("^3 mm$"))
    app.shot("2-chon-vat-lieu")
    app.click("Soi file")
    app.shot("3-soi", settle=1)
    for _ in range(8):
        if app.has(re.compile("^Nối")):
            break
        app.click("File cần xem tiếp", counts=False)
    app.shot("4-cho-ho", settle=1)
    app.click(re.compile("^Nối"))
    app.shot("4-sau-noi", settle=1)
    for _ in range(3):
        if not app.has("Đúng hết", enabled=True):
            break
        app.click("Đúng hết")
    app.write("Khách", "Cơ khí Hoàng Long")
    app.shot("5-san-sang")
    app.click("Xếp tấm", timeout=5)
    app.wait("xếp tấm", lambda: app.has("Lưu và in báo giá", enabled=True), timeout=120)
    app.shot("6-tam", settle=1)
    app.click("Lưu và in báo giá")
    pdf = app.wait("ra PDF", lambda: list((app.data / "ban-in").rglob("*Báo giá*.pdf")))[0]
    stage.note(pdf.name)
    time.sleep(3)
    close_readers()
    app.click("Xuất file cắt")
    app.window("Xuất file cắt")
    out = stage.home / "usb"
    app.write("Thư mục hoặc USB", str(out))
    app.shot("7-xuat")
    app.click("Xuất file")
    app.find("Xong")
    app.shot("8-da-xuat")
    app.click("Xong")
    app.click("Đã cắt xong")
    app.click("Đã cắt xong", inside=app.message())
    app.shot("9-da-cat", settle=1)
    stage.note(f"{len(app.actions)} thao tác, file: {sorted(path.name for path in out.glob('*'))}")
    stage.note(f"handle {app.handles()}, {app.memory_mb()} MB")


@scenario
def sao_luu(stage):
    """A backup, a change after it, and the backup brought back."""
    app = stage.start()
    make_order(app, "TIỆM VÀNG AN")
    number = app.orders()[0]["Number"]
    zip_path = stage.home / "usb" / "sao luu.zip"
    zip_path.parent.mkdir()
    app.click("Thông tin xưởng")
    app.shot("1-trang")
    app.click("Sao lưu ra file")
    app.choose_file("Sao lưu dữ liệu xưởng", zip_path)
    app.wait("sao lưu", zip_path.exists)
    app.click("Đơn hàng")
    app.click("Xoá", timeout=10)
    time.sleep(1)
    app.shot("2-da-xoa")
    if app.orders():
        raise DriveError("the order is still in the list after removing it")
    app.click("Thông tin xưởng")
    app.click("Khôi phục")
    app.choose_file("Chọn file sao lưu", zip_path)
    app.shot("3-hoi")
    app.click("Khôi phục", inside=app.message())
    app.wait("khôi phục", lambda: [order["Number"] for order in app.orders()] == [number])
    app.shot("4-khoi-phuc")
    broken = stage.home / "usb" / "hong.zip"
    broken.write_bytes(b"khong phai zip")
    app.click("Khôi phục")
    app.choose_file("Chọn file sao lưu", broken)
    app.shot("5-file-hong", settle=1)
    app.click("Đã hiểu", inside=app.message())
    app.click("Đơn hàng")
    app.shot("6-con-don", settle=1)


@scenario
def tat_ngang(stage):
    """The app is killed in the middle of a sign and of a laser quote; both are there next time."""
    files = customer_files.write(stage.home / "khach gui")
    app = stage.start()
    app.click("Làm biển chữ nổi")
    type_sign(app, "PHỞ THÌN BỜ HỒ")
    wait_price(app)
    app.click("Báo giá laser")
    app.click("Chọn file")
    app.choose_files("Chọn file khách gửi", [files / "ban ma thep 5mm x12.dxf"])
    app.wait("đọc file", lambda: app.has(NEXT_LASER, enabled=True))
    app.write("Khách", "Anh Long")
    time.sleep(6)
    app.kill()
    again = stage.start()
    again.click("Làm biển")
    again.find("Làm tiếp")
    again.shot("1-con-bien")
    again.click("Làm tiếp")
    if again.find("Chữ dòng 1", "Edit").window_text() != "PHỞ THÌN BỜ HỒ":
        raise DriveError("the sign did not come back as typed")
    again.shot("2-bien-da-ve", settle=1)
    again.click("Báo giá laser")
    again.wait("mở lại báo giá", lambda: again.has(NEXT_LASER, enabled=True))
    again.shot("3-con-laser", settle=1)
    if again.find("Khách", "Edit").window_text() != "Anh Long":
        raise DriveError("the customer of the laser quote did not come back")


@scenario
def hai_cua_so(stage):
    """Double-clicking the icon again brings the open window forward."""
    app = stage.start()
    app.click("Làm biển chữ nổi")
    type_sign(app, "MỘT")
    app.keys("{VK_LWIN down}d{VK_LWIN up}", wait=1)
    second = AppUnderTest(stage.exe, stage.home / "a", stage.shots, stage.name)
    second.process.wait(20)
    time.sleep(1)
    app.shot("1-hien-lai")
    if second.process.returncode != 0:
        raise DriveError(f"the second start ended with {second.process.returncode}")
    type_sign(app, "MỘT HAI")
    stage.note("lần mở thứ hai tự nhường và gọi cửa sổ cũ lên")


@scenario
def nang_cao(stage):
    """The original nesting window: opened from the shop, parts nested, written for a shop's machine."""
    files = customer_files.write(stage.home / "khach gui")
    app = stage.start()
    app.click("Xếp tấm nâng cao")
    app.wait("mở cửa sổ xếp", lambda: app.has("Tệp", "MenuItem"), timeout=40)
    app.shot("1-mo", settle=2)
    dump(app)
    for menu in ("Tệp", "Sửa", "Xem", "Công cụ", "Bản xếp", "Tấm", "Cửa sổ", "Trợ giúp"):
        if item := app.has(menu, "MenuItem"):
            app.click(item)
            app.shot(f"2-menu-{len(app.texts)}", settle=0.3)
            app.keys("{ESC}{ESC}")
    if not app.has("Nhập bản vẽ"):
        app.click("Mới")
        time.sleep(1)
    app.click("Bản xếp", "MenuItem")
    app.click("Nhập bản vẽ", "MenuItem")
    app.choose_files("^(Open|Mở)$", [files / "ban ma thep 5mm x12.dxf", files / "gan tang cung thep 5mm x8.dxf"])
    app.find("Nhận", timeout=30)
    app.shot("3-nhap-ban-ve", settle=1.5)
    app.click("Nhận")
    app.shot("4-da-nhap", settle=1)
    app.click("Xếp tự động")
    app.find("Bắt đầu xếp")
    app.shot("5-xep-tu-dong", settle=1)
    app.click("Bắt đầu xếp")
    time.sleep(1)
    app.shot("6-dang-xep")
    app.wait("xếp xong", lambda: app.has("Dùng phương án này", enabled=True), timeout=60)
    app.click("Dùng phương án này")
    app.shot("8-tren-tam", settle=1.5)
    out = stage.home / "usb"
    app.click("Tệp", "MenuItem")
    app.click("Xuất cho máy ở xưởng...", "MenuItem")
    dialog = app.window("^Xuất cho máy ở xưởng$")
    app.pick("Máy cắt", "DXF laser kim loại", inside=dialog)
    app.write("Thư mục hoặc USB", str(out))
    app.shot("9-xuat")
    app.click("Xuất file", inside=dialog)
    app.find("Xong")
    app.shot("10-da-xuat")
    app.click("Xong")
    stage.note(f"file cho máy: {sorted(path.name for path in out.rglob('*') if path.is_file())}")
    if not list(out.rglob("*.dxf")):
        raise DriveError("no file for the machine was written")
    app.keys("%{F4}", wait=1)
    app.shot("11-hoi-luu")
    if no := app.has(re.compile("^(Không|No)$"), timeout=3):
        app.click(no)
    app.find("Báo giá cắt laser", timeout=10)
    app.shot("12-ve-xuong", settle=1)
    stage.note(f"cài đặt: {sorted(path.name for path in app.settings.iterdir())}")
    stage.note(f"handle {app.handles()}, {app.memory_mb()} MB")


@scenario
def go_bay(stage):
    """Wrong numbers, pasted text and a lost focus must give a sentence, never a crash."""
    app = stage.start()
    app.click("Làm biển chữ nổi")
    type_sign(app, "AN")
    height = re.compile("^Cao chữ dòng 1$")
    for text in ("abc", "-5", "1e9", "99999999999", "", "12,5", "300"):
        app.write(height, text)
        app.shot(f"1-cao-{len(app.texts)}", settle=0.4)
    type_sign(app, "😀 ㊙ \u0301 " + "W" * 120)
    time.sleep(2)
    app.shot("2-chu-la")
    type_sign(app, "AN")
    wait_price(app)
    app.click("Bảng giá")
    app.shot("3-bang-gia", settle=1)
    app.click("Trang chủ")
    app.shot("4-trang-chu", settle=1)


@scenario
def man_nho(stage):
    """Every page on the screens Windows gives the app on laptops with enlarged text."""
    app = stage.start()
    files = customer_files.write(stage.home / "khach gui")
    make_order(app, "CÀ PHÊ MINH ANH")
    app.click("Báo giá laser")
    app.click("Chọn file")
    app.choose_files("Chọn file khách gửi", sorted(files.iterdir()))
    app.wait("đọc file", lambda: app.has(NEXT_LASER, enabled=True))
    for width, height in ((1280, 720), (1024, 768)):
        size = set_screen(width, height)
        time.sleep(1)
        for page in PAGES:
            app.click(page)
            app.shot(f"{size[0]}-{PAGES.index(page) + 1}", settle=1)
    set_screen(1366, 768)


@scenario
def dong_mo(stage):
    """D3: closed the usual way with unsaved work, opened again, everything is as it was."""
    app = stage.start()
    make_order(app, "NHÀ THUỐC ĐỨC TÍN")
    app.click("Làm biển mới") if app.has("Làm biển mới") else app.click("Đơn mới")
    type_sign(app, "CHƯA LƯU")
    wait_price(app)
    app.keys("%{F4}")
    app.shot("1-hoi-luu")
    no = app.find("Không lưu", inside=app.message())
    app.click_at(no.rectangle().mid_point().x, no.rectangle().mid_point().y)
    app.process.wait(15)
    again = stage.start()
    again.shot("2-mo-lai", settle=1.5)
    again.click("Làm biển")
    again.find("Làm tiếp")
    again.click("Đơn hàng")
    again.shot("3-don-hang", settle=1.5)
    again.click("Giới thiệu")
    again.shot("4-gioi-thieu")
    again.keys("{ESC}")
    close_readers()
    again.click("Hướng dẫn")
    again.keys("%{F4}", wait=5)
    if browser_is_open():
        raise DriveError("closing the guide while it loads opened it in the browser")
    again.click("Hướng dẫn")
    again.window("Hướng dẫn VietnamNest$")
    again.shot("5-huong-dan", settle=2)
    again.keys("%{F4}")
    again.no_window("Hướng dẫn")
    if again.close() != 0:
        raise DriveError(f"ended with {again.process.returncode}")


@scenario
def chu_to(stage):
    """Windows text at 150 % on a full HD screen, as many laptops have it."""
    stage.note(f"màn {set_screen(1920, 1080)}, cỡ chữ {set_scale(150)}")
    try:
        app = stage.start()
        app.shot("1-trang-chu", settle=1)
        app.click("Làm biển")
        type_sign(app, "CÀ PHÊ")
        wait_price(app)
        app.shot("2-bien", settle=1)
        app.click("Xếp tấm nâng cao")
        app.shot("3-nang-cao", settle=4)
    finally:
        stage.note(f"trả lại {set_scale(100)}, {set_screen(1366, 768)}")


@scenario
def het_han(stage):
    """Past the 30 days: no new order and no cut file, but old orders open and print; a key lifts it all."""
    app = stage.start()
    make_order(app, "TIỆM BÁNH AN")
    known = [order["Number"] for order in app.orders()]
    app.kill()
    use_up_trial(app.settings / "ban-quyen.json")
    app = stage.start()
    app.click("Giới thiệu")
    app.shot("1-gioi-thieu")
    app.keys("{ESC}")

    app.click("Làm biển")
    type_sign(app, "ĐƠN MỚI")
    wait_price(app)
    lay_out(app)
    app.click("Lưu và in báo giá")
    refuse_key(app, "2-chan-don-moi")
    if [order["Number"] for order in app.orders()] != known:
        raise DriveError("a new order was saved after the trial")

    app.click("Đơn hàng")
    time.sleep(1.5)  # The buttons move down while the order fills in above them.
    app.click("Nhân bản")
    refuse_key(app, "3-chan-nhan-ban")
    shutil.rmtree(app.data / "ban-in")
    app.click("Mở đơn")
    app.click("Không lưu", inside=app.message()) if app.has("Không lưu", timeout=2) else None
    app.shot("4-don-cu", settle=1)
    for paper in ("Báo giá", "Phiếu sản xuất", "Phiếu cắt từng tấm"):
        print_again(app, paper)
    app.click("Xuất file cắt")
    refuse_key(app, "5-chan-xuat-file")
    if (app.data / "file-cat").exists():
        raise DriveError("a cut file was written after the trial")

    app.click("Xuất file cắt")
    app.write("Dán khoá vào đây", "VN1-SAI")
    app.click("Dùng khoá này")
    app.shot("6-khoa-sai")
    app.write("Dán khoá vào đây", os.environ["DRIVE_LICENSE_KEY"])
    app.click("Dùng khoá này")
    app.window("Xuất file cắt")
    app.click("Xuất file")
    app.find("Xong", timeout=30)
    app.shot("7-da-mo-khoa")
    app.click("Xong")


def use_up_trial(path):
    """Moves the first day back, as if the app had been used for 31 days."""
    kept = json.loads(path.read_text("utf-8-sig"))
    kept["FirstDay"] = (date.today() - timedelta(days=31)).isoformat()
    path.write_text(json.dumps(kept), encoding="utf-8")


def refuse_key(app, shot):
    """The license window came up; the person has no key yet."""
    dialog = app.window("^Khoá bản quyền$")
    app.shot(shot)
    app.click("Để sau", inside=dialog)


def print_again(app, paper):
    """Prints a paper of the order that is open, from the menu of the print button."""
    app.click("In")
    app.click(re.compile(f"^{paper}"), "MenuItem")
    app.wait(f"in {paper.lower()}", lambda: list((app.data / "ban-in").rglob(f"*{paper}*.pdf")), timeout=30)
    time.sleep(3)
    close_readers()


NEXT_LASER = re.compile("^(Tới dòng còn thiếu|Đúng hết|Xếp tấm)$")
PAGES = ["Trang chủ", "Làm biển", "Báo giá laser", "Đơn hàng", "Kho tấm thừa", "Bảng giá", "Thông tin xưởng"]


def make_order(app, text):
    app.click("Làm biển")
    type_sign(app, text)
    wait_price(app)
    lay_out(app)
    save_and_print(app)
    time.sleep(3)
    close_readers()


def dump(app):
    for element in app.all():
        try:
            info = element.element_info
            box = info.rectangle
            if box.width() > 0 and info.name:
                print(f"  {info.control_type:<12} {info.name!r} {info.automation_id!r} {box}", flush=True)
        except Exception:
            continue


def usual_scenarios():
    """All of them, less the one that needs a key when none was given."""
    return [name for name in SCENARIOS if name != "het-han" or os.environ.get("DRIVE_LICENSE_KEY")]


def run(name, exe, shots):
    print(f"== {name}", flush=True)
    stage = Stage(exe, shots, name)
    began = time.perf_counter()
    failure = None
    try:
        SCENARIOS[name](stage)
    except Exception as error:
        failure = str(error) if isinstance(error, DriveError) else traceback.format_exc()
        print(f"  FAILED {failure}", flush=True)
        for app in stage.apps:
            try:
                app.shot("HONG")
                print("  trouble:", app.trouble, flush=True)
            except Exception as second:
                print(f"  {second}", flush=True)
    for app in stage.apps:
        log = app.log()
        if log:
            print(log, flush=True)
            failure = failure or "the app wrote an error log"
        app.kill()
    close_readers()
    result = {
        "name": name,
        "failure": failure,
        "seconds": round(time.perf_counter() - began, 1),
        "notes": stage.notes,
        "runs": [{"actions": app.actions, "times": app.times} for app in stage.apps],
        "texts": {f"{i}/{shot}": words for i, app in enumerate(stage.apps) for shot, words in app.texts.items()},
    }
    for shot, texts in result["texts"].items():
        for text in english.left_in_english(texts, ENGLISH):
            print(f"    ENGLISH {shot}: {text!r}", flush=True)
            result["failure"] = result["failure"] or f"English on {shot}: {text}"
        # Only the about box and the help name the project this app grew from, as its license asks.
        if "gioi-thieu" not in shot and "huong-dan" not in shot and any("opennest" in text.lower() for text in texts):
            result["failure"] = result["failure"] or f"OpenNest on {shot}"
    for app in stage.apps:
        for what, seconds in app.times:
            print(f"    {what}: {seconds} s", flush=True)
    return result


def main():
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*", help="scenarios to run, all when left out")
    parser.add_argument("--exe", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--screen", default="1366x768")
    chosen = parser.parse_args()
    chosen.out.mkdir(parents=True, exist_ok=True)
    print("Screen:", set_screen(*map(int, chosen.screen.split("x"))), flush=True)
    results = [run(name, chosen.exe.resolve(), chosen.out.resolve()) for name in chosen.names or usual_scenarios()]
    (chosen.out / "ket-qua.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    failed = [result["name"] for result in results if result["failure"]]
    print(f"{len(results) - len(failed)} passed, failed: {', '.join(failed) or 'none'}", flush=True)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

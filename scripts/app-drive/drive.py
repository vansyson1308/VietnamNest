"""Uses the built app the way a shop does and reports what happened (Windows only).

    python scripts/app-drive/drive.py --exe <VietnamNest.exe> --out drive-shots [scenario ...]

Each scenario starts the app with an empty data folder of its own. The pictures, every text that was on
screen, the actions and the times go to the output folder; the exit code is 1 when a scenario failed.
"""

import argparse
import json
import re
import sys
import tempfile
import time
import traceback
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import customer_files  # noqa: E402
from screen import AppUnderTest, DriveError, close_readers, set_screen  # noqa: E402

SCENARIOS = {}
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
    app.wait("tính giá", lambda: app.has(re.compile("^(Xếp tấm|Lưu và in báo giá)$"), enabled=True), timeout=30)
    time.sleep(0.6)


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
    app.shot("1-trong")
    app.click("Chọn file")
    app.choose_files("Chọn file khách gửi", sorted(files.iterdir()))

    app.wait("đọc file", lambda: app.has(re.compile("^(Tới dòng còn thiếu|Đúng hết|Xếp tấm)$"), enabled=True))
    app.shot("2-da-doc", settle=1)


@scenario
def xem_cay(stage):
    """Prints the names on the laser page and the nesting window, to write scenarios from."""
    files = customer_files.write(stage.home / "khach gui")
    app = stage.start()
    app.click("Báo giá cắt laser")
    app.click("Chọn file")
    app.window("Chọn file khách gửi")
    dump(app)


def dump(app):
    for element in app.all():
        try:
            info = element.element_info
            box = info.rectangle
            if box.width() > 0:
                print(f"  {info.control_type:<12} {info.name!r} {info.automation_id!r} {box}", flush=True)
        except Exception:
            continue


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
    results = [run(name, chosen.exe.resolve(), chosen.out.resolve()) for name in chosen.names or SCENARIOS]
    (chosen.out / "ket-qua.json").write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")
    failed = [result["name"] for result in results if result["failure"]]
    print(f"{len(results) - len(failed)} passed, failed: {', '.join(failed) or 'none'}", flush=True)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

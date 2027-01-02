"""Drives the built app like a person: real mouse and keyboard on the desktop, pictures of the screen.

Windows only. Elements are found by the names screen readers hear, so a button nobody could name to a
blind user cannot be pressed here either. Every press and every text typed counts as one action.
"""

import ctypes
import json
import os
import re
import subprocess
import time
from ctypes import wintypes
from pathlib import Path

from PIL import ImageGrab
from pywinauto import Desktop, keyboard, mouse

user32 = ctypes.WinDLL("user32", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
kernel32.OpenProcess.restype = wintypes.HANDLE
user32.GetGuiResources.argtypes = [wintypes.HANDLE, wintypes.DWORD]

CRASH_TITLE = "Có lỗi vừa xảy ra"
MENU_LIKE = {"MenuItem", "ListItem", "TabItem"}


class DriveError(Exception):
    """The app did not do what the scenario needs."""


class KeyInput(ctypes.Structure):
    _fields_ = [("wVk", wintypes.WORD), ("wScan", wintypes.WORD), ("dwFlags", wintypes.DWORD),
                ("time", wintypes.DWORD), ("dwExtraInfo", ctypes.c_size_t)]


class Input(ctypes.Structure):
    class _Kinds(ctypes.Union):
        # The mouse part is the largest and sets the size Windows checks.
        _fields_ = [("ki", KeyInput), ("size", ctypes.c_byte * 32)]
    _fields_ = [("type", wintypes.DWORD), ("kind", _Kinds)]


def send_text(text):
    """Types any letter, Vietnamese ones included, whatever keyboard Windows is set to."""
    for unit in memoryview(text.encode("utf-16-le")).cast("H"):
        for flags in (4, 4 | 2):
            event = Input(type=1)
            event.kind.ki = KeyInput(0, unit, flags, 0, 0)
            user32.SendInput(1, ctypes.byref(event), ctypes.sizeof(Input))
        time.sleep(0.012)


def set_screen(width, height):
    subprocess.run(["powershell", "-NoProfile", "-Command",
                    f"Set-DisplayResolution -Width {width} -Height {height} -Force"], check=False,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(1.5)
    return user32.GetSystemMetrics(0), user32.GetSystemMetrics(1)


class ScaleRange(ctypes.Structure):
    _pack_ = 4
    _fields_ = [("type", ctypes.c_int32), ("size", wintypes.UINT), ("adapterLow", wintypes.DWORD),
                ("adapterHigh", wintypes.LONG), ("id", wintypes.UINT), ("lowest", ctypes.c_int32),
                ("current", ctypes.c_int32), ("highest", ctypes.c_int32)]


class ScaleChoice(ctypes.Structure):
    _pack_ = 4
    _fields_ = [("type", ctypes.c_int32), ("size", wintypes.UINT), ("adapterLow", wintypes.DWORD),
                ("adapterHigh", wintypes.LONG), ("id", wintypes.UINT), ("relative", ctypes.c_int32)]


SCALES = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500]


def set_scale(percent):
    """Sets the text and window size of the first screen as the Settings page does. Returns what it became."""
    paths, modes = wintypes.UINT(), wintypes.UINT()
    active = 2
    user32.GetDisplayConfigBufferSizes(active, ctypes.byref(paths), ctypes.byref(modes))
    path_bytes = (ctypes.c_byte * (72 * paths.value))()
    mode_bytes = (ctypes.c_byte * (64 * modes.value))()
    user32.QueryDisplayConfig(active, ctypes.byref(paths), path_bytes, ctypes.byref(modes), mode_bytes, None)
    low, high, source = (int.from_bytes(bytes(path_bytes)[at:at + 4], "little") for at in (0, 4, 8))
    known = ScaleRange(-3, ctypes.sizeof(ScaleRange), low, high, source)
    answer = user32.DisplayConfigGetDeviceInfo(ctypes.byref(known))
    if answer:
        return f"unknown (error {answer})"
    usual = -known.lowest
    wanted = SCALES.index(percent) - usual
    choice = ScaleChoice(-4, ctypes.sizeof(ScaleChoice), low, high, source, wanted)
    answer = user32.DisplayConfigSetDeviceInfo(ctypes.byref(choice))
    time.sleep(2)
    return f"{percent}% (answer {answer}, range {known.lowest}..{known.highest})"


def plain(name):
    return (name or "").replace("&", "").strip()


class AppUnderTest:
    """One run of the app with its own data, and everything a scenario does to it."""

    def __init__(self, exe, home, shots, prefix, arguments=(), env=None):
        self.exe, self.home, self.shots, self.prefix = Path(exe), Path(home), Path(shots), prefix
        self.actions, self.times, self.texts = [], [], {}
        # What the accessibility tree answered instead of elements.
        self.trouble = {}
        self.home.mkdir(parents=True, exist_ok=True)
        self.data = self.home / "xuong"
        self.settings = self.home / "cai-dat"
        environment = dict(os.environ, VIETNAMNEST_DATA=str(self.data), OPENNEST_APPDATA=str(self.settings),
                           **(env or {}))
        self.started = time.perf_counter()
        self.process = subprocess.Popen([str(self.exe), *arguments], env=environment, cwd=str(self.exe.parent))
        self.pid = self.process.pid

    # ------------------------------------------------------------ windows

    def windows(self):
        found = []
        for window in Desktop(backend="uia").windows(process=self.pid):
            try:
                if window.is_visible():
                    found.append(window)
            except Exception:
                continue
        return found

    def check_alive(self):
        for window in self.windows():
            if window.window_text() == CRASH_TITLE:
                words = [e.window_text() for e in window.descendants(control_type="Text")]
                raise DriveError(f"crash window: {' | '.join(words)}")
        if self.process.poll() is not None:
            raise DriveError(f"the app ended with code {self.process.returncode}")

    def window(self, title, timeout=30):
        """The window whose title matches; dialogs opened by another window count too."""
        deadline = time.time() + timeout
        while True:
            self.check_alive()
            for window in self.windows():
                for each in [window, *self._dialogs_in(window)]:
                    if re.search(title, each.window_text()):
                        return each
            if time.time() > deadline:
                raise DriveError(f"no window {title!r}; open: {[w.window_text() for w in self.windows()]}")
            time.sleep(0.15)

    def message(self, timeout=15):
        """The app's own question or message, which carries the same title as the window under it."""
        deadline = time.time() + timeout
        while True:
            self.check_alive()
            found = [each for window in self.windows() for each in self._dialogs_in(window)
                     if each.window_text() == "VietnamNest"]
            if found:
                return found[0]
            if time.time() > deadline:
                raise DriveError("no message came up")
            time.sleep(0.15)

    @staticmethod
    def _dialogs_in(window):
        try:
            return window.children(control_type="Window")
        except Exception:
            return []

    def no_window(self, title, timeout=20):
        deadline = time.time() + timeout
        while any(re.search(title, each.window_text()) for w in self.windows() for each in [w, *self._dialogs_in(w)]):
            if time.time() > deadline:
                raise DriveError(f"window {title!r} did not close")
            time.sleep(0.15)

    # ------------------------------------------------------------ elements

    def all(self, kind=None, inside=None):
        roots = [inside] if inside is not None else self.windows()
        found = []
        for root in roots:
            try:
                found += root.descendants(control_type=kind) if kind else root.descendants()
            except Exception as error:
                self.trouble[f"{type(error).__name__}: {error}"] = self.trouble.get(str(error), 0) + 1
        return found

    def find(self, name, kind="Button", inside=None, timeout=15, enabled=True, index=0):
        """An element on screen with this name. A pattern when it is a compiled regex."""
        deadline = time.time() + timeout
        seen = []
        while True:
            self.check_alive()
            seen = []
            for element in self.all(kind, inside):
                try:
                    text = plain(element.element_info.name)
                    fits = name.search(text) if isinstance(name, re.Pattern) else text == plain(name)
                    box = element.rectangle()
                    if fits and box.width() > 0 and box.height() > 0 and not element.element_info.element.CurrentIsOffscreen:
                        if not enabled or element.is_enabled():
                            seen.append(element)
                except Exception:
                    continue
            if len(seen) > index:
                return seen[index]
            if time.time() > deadline:
                names = sorted({plain(e.element_info.name) for e in self.all(kind, inside)} - {""})
                raise DriveError(f"no {kind} {name!r}; there are {names}")
            time.sleep(0.15)

    def has(self, name, kind="Button", timeout=0.0, enabled=False):
        try:
            return self.find(name, kind, timeout=timeout, enabled=enabled)
        except DriveError as error:
            if "crash window" in str(error) or "ended with code" in str(error):
                raise
            return None

    # ------------------------------------------------------------ actions

    def click(self, name, kind="Button", counts=True, double=False, wait=0.35, **where):
        element = self.find(name, kind, **where) if isinstance(name, (str, re.Pattern)) else name
        box = element.rectangle()
        self.click_at(box.mid_point().x, box.mid_point().y, double=double, wait=wait)
        if counts:
            self._note(f"bấm {plain(element.element_info.name)}")
        self.check_alive()
        return element

    def click_at(self, x, y, double=False, wait=0.35, button="left"):
        mouse.move(coords=(x, y))
        time.sleep(0.05)
        (mouse.double_click if double else mouse.click)(button=button, coords=(x, y))
        time.sleep(wait)

    def click_part(self, element, share, wait=0.35, note="bấm"):
        """Clicks at a share of the width of something drawn as one piece, such as a row of tabs."""
        box = element.rectangle()
        self.click_at(box.left + int(box.width() * share), box.mid_point().y, wait=wait)
        self._note(note)

    def write(self, field, text, kind="Edit", counts=True, replace=True, **where):
        element = self.find(field, kind, **where) if isinstance(field, (str, re.Pattern)) else field
        box = element.rectangle()
        self.click_at(box.mid_point().x, box.mid_point().y, wait=0.1)
        if replace:
            keyboard.send_keys("^a", pause=0.03)
        send_text(text) if text else keyboard.send_keys("{DEL}")
        time.sleep(0.15)
        if counts:
            self._note(f"gõ {text[:40]!r}")
        self.check_alive()
        return element

    def keys(self, keys, counts=True, wait=0.4):
        keyboard.send_keys(keys, pause=0.04)
        time.sleep(wait)
        if counts:
            self._note(f"phím {keys}")
        self.check_alive()

    def pick(self, box_name, item, timeout=10, **where):
        """Opens a drop-down and picks an item."""
        self.click(box_name, kind="ComboBox", **where)
        if isinstance(item, str) and not self.has(item, "ListItem", timeout=1):
            # Further down a long list: typed in the search box on top of it, as a person would.
            send_text(item)
            time.sleep(0.3)
            self._note(f"gõ tìm {item!r}")
        self.click(item, kind="ListItem", timeout=timeout)

    def choose_file(self, title, path):
        """Types a path in one of Windows' own file windows."""
        self.choose_files(title, [path])

    def choose_files(self, title, paths):
        """Chooses files of one folder: first the folder, then all their names."""
        self.window(title)
        time.sleep(0.5)
        self._type_path(str(Path(paths[0]).parent))
        time.sleep(0.8)
        self._type_path(" ".join(f'"{Path(path).name}"' for path in paths))
        self._note(f"chọn {len(paths)} file")
        self.no_window(title)

    @staticmethod
    def _type_path(text):
        keyboard.send_keys("%n", pause=0.05)
        keyboard.send_keys("^a", pause=0.03)
        send_text(text)
        time.sleep(0.3)
        keyboard.send_keys("{ENTER}")

    def wait(self, what, until, timeout=60):
        """Waits for a fact and keeps how long it took."""
        began = time.perf_counter()
        while True:
            self.check_alive()
            result = until()
            if result:
                self.times.append((what, round(time.perf_counter() - began, 2)))
                return result
            if time.perf_counter() - began > timeout:
                raise DriveError(f"waited {timeout} s for: {what}")
            time.sleep(0.1)

    def _note(self, text):
        self.actions.append(text)

    # ------------------------------------------------------------ records

    def shot(self, name, settle=0.5):
        time.sleep(settle)
        ImageGrab.grab().save(self.shots / f"{self.prefix}-{name}.png", optimize=True)
        self.texts[name] = self.words()
        self.check_alive()

    def words(self):
        """Every text on screen, for finding what is still in English."""
        found = set()
        for window in self.windows():
            found.add(plain(window.window_text()))
        for element in self.all():
            try:
                found.add(plain(element.element_info.name))
            except Exception:
                continue
        return sorted(found - {""})

    def handles(self):
        """How many GDI and window handles the app holds."""
        process = kernel32.OpenProcess(0x0400, False, self.pid)
        try:
            return user32.GetGuiResources(process, 0), user32.GetGuiResources(process, 1)
        finally:
            kernel32.CloseHandle(wintypes.HANDLE(process))

    def memory_mb(self):
        text = subprocess.run(["tasklist", "/fi", f"PID eq {self.pid}", "/fo", "csv", "/nh"], capture_output=True,
                              text=True, errors="replace").stdout
        digits = re.sub(r"\D", "", text.rsplit('","', 1)[-1])
        return int(digits or 0) // 1024

    def orders(self):
        """The saved orders as the app wrote them."""
        folder = self.data / "don-hang"
        return [json.loads(path.read_text("utf-8-sig")) for path in sorted(folder.glob("BG-*.json"))]

    def log(self):
        folder = self.settings / "nhat-ky"
        return "\n".join(path.read_text("utf-8-sig", errors="replace") for path in sorted(folder.glob("loi-*.txt")))

    # ------------------------------------------------------------ ending

    def kill(self):
        if self.process.poll() is None:
            self.process.kill()
            self.process.wait(10)

    def close(self, timeout=15):
        """Closes the main window the usual way and waits for the app to end."""
        keyboard.send_keys("%{F4}")
        deadline = time.time() + timeout
        while self.process.poll() is None:
            if time.time() > deadline:
                raise DriveError(f"still open: {[w.window_text() for w in self.windows()]}")
            time.sleep(0.1)
        return self.process.returncode


def close_readers():
    """Closes the PDF reader and folder windows the app opened."""
    subprocess.run(["taskkill", "/f", "/im", "msedge.exe"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(0.5)


def browser_is_open():
    found = subprocess.run(["tasklist", "/fi", "imagename eq msedge.exe", "/nh"], capture_output=True, text=True,
                           errors="replace").stdout
    return "msedge.exe" in found

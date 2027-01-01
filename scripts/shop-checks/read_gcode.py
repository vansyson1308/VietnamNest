"""Runs a router program the way a simple controller would and checks that it is safe."""
import math
import re

ALLOWED_G = {0, 1, 17, 21, 54, 90}
ALLOWED_M = {3, 5, 30}
WORD = re.compile(r"([A-Z])(-?\d+(?:\.\d+)?)")


def run(path, router, problems):
    """Returns the cutting moves as (from, to) pairs of (x, y, z)."""
    raw = open(path, "rb").read()
    if any(byte > 126 or (byte < 32 and byte not in (10, 13)) for byte in raw):
        problems.append("holds characters a controller may stop on")
    if raw.count(b"\n") != raw.count(b"\r\n"):
        problems.append("does not end every line with CR LF")
    lines = raw.decode("latin-1").split("\r\n")
    top = router["thickness"] if router["zero"] == "table" else 0.0
    machine = Machine(top, router, problems)
    for count, line in enumerate(lines, 1):
        if len(line) >= 80:
            problems.append(f"line {count} is {len(line)} characters long")
        if line:
            machine.line(count, line)
    machine.finish()
    return machine.cuts


class Machine:
    def __init__(self, top, router, problems):
        self.top, self.router, self.problems = top, router, problems
        self.x = self.y = self.z = None
        self.motion = self.feed = None
        self.modes, self.spindle, self.ended = set(), False, False
        self.cuts = []

    def fail(self, count, text):
        if len(self.problems) < 40:
            self.problems.append(f"line {count}: {text}")

    def line(self, count, line):
        if WORD.sub("", line).strip():
            self.fail(count, f"holds something other than plain words: {line!r}")
        if self.ended:
            self.fail(count, "comes after M30")
        target = {}
        for letter, value in WORD.findall(line):
            if letter == "G":
                self.g_word(count, int(float(value)))
            elif letter == "M":
                self.m_word(count, int(float(value)))
            elif letter in "XYZF":
                target[letter] = float(value)
            elif letter == "S":
                if float(value) <= 0:
                    self.fail(count, "turns the spindle at no speed")
            else:
                self.fail(count, f"uses the word {letter}")
        if "F" in target:
            self.feed = target.pop("F")
        if target:
            self.move(count, target)

    def g_word(self, count, code):
        if code not in ALLOWED_G:
            self.fail(count, f"uses G{code:02}")
        if code in (0, 1):
            self.motion = code
        else:
            self.modes.add(code)

    def m_word(self, count, code):
        if code not in ALLOWED_M:
            self.fail(count, f"uses M{code:02}")
        if code == 3:
            self.spindle = True
        if code == 5:
            if self.z is None or self.z <= self.top:
                self.fail(count, "stops the spindle with the bit in the sheet")
            self.spindle = False
        if code == 30:
            self.ended = True

    def move(self, count, target):
        if not {17, 21, 54, 90} <= self.modes:
            self.fail(count, "moves before the modes are set")
        if self.motion is None:
            self.fail(count, "moves without G00 or G01")
        old = (self.x, self.y, self.z)
        new = (target.get("X", self.x), target.get("Y", self.y), target.get("Z", self.z))
        self.x, self.y, self.z = new
        if None in old:
            self.first_moves(count, old, target)
            return
        sideways = math.hypot(new[0] - old[0], new[1] - old[1])
        if self.motion == 0:
            if sideways > 0 and min(old[2], new[2]) < self.top + 1:
                self.fail(count, "travels sideways with the bit low")
            if new[2] < old[2]:
                self.fail(count, "drops at full speed")
            return
        if not self.feed or self.feed <= 0:
            self.fail(count, "cuts without a feed")
        if min(old[2], new[2]) < self.top - 1e-9:
            if not self.spindle:
                self.fail(count, "cuts with the spindle off")
            self.cuts.append((old, new))
        down = min(old[2], self.top) - new[2]
        # Behind a tab the bit drops back into the slot it has already cut down to the last pass.
        tab = self.router["tabHeight"] + self.router["through"] if self.router["tabs"] else 0
        if down > max(self.router["pass"], tab) + 2e-3:
            self.fail(count, f"goes {down:.3f} mm deeper in one move")
        table = self.router["table"]
        if not (0 <= new[0] <= table[0] and 0 <= new[1] <= table[1]):
            self.fail(count, f"leaves the table at X{new[0]} Y{new[1]}")

    def first_moves(self, count, old, target):
        if old[2] is None and ("X" in target or "Y" in target):
            self.fail(count, "moves sideways before the bit is raised")
        if self.z is not None and self.z < self.top + 1:
            self.fail(count, "starts with the bit low")

    def finish(self):
        if not self.ended:
            self.problems.append("does not end with M30")
        if self.spindle:
            self.problems.append("leaves the spindle running")
        if self.z is None or self.z <= self.top:
            self.problems.append("leaves the bit down")

"""Firebase 이벤트 JSON 분석기.

파일을 창에 끌어다 놓으면 JSON(또는 줄마다 JSON 객체가 있는 JSONL/NDJSON 등)으로 파싱하고
성공/실패를 표시하고, 게임 이벤트 형식이 아니면 거부한다. 맞으면 events 를 이벤트 이름별로 집계한다. 확장자는 따지지 않는다.

필요 패키지: pip install tkinterdnd2
"""

import json
import re
import time
import tkinter as tk
from collections import Counter, defaultdict
from tkinter import filedialog, ttk
from pathlib import Path

from tkinterdnd2 import DND_FILES, TkinterDnD


def parse_file(path: Path):
    """파일을 파싱해 데이터를 돌려준다. 실패하면 예외를 던진다."""
    text = path.read_text(encoding="utf-8-sig")
    try:
        return json.loads(text)
    except json.JSONDecodeError as whole_error:
        # BigQuery 내보내기처럼 줄마다 JSON 객체가 있는 형식(JSONL/NDJSON)
        lines = [line for line in text.splitlines() if line.strip()]
        if len(lines) < 2:
            raise whole_error
        records = []
        for number, line in enumerate(lines, 1):
            try:
                records.append(json.loads(line))
            except json.JSONDecodeError as e:
                raise ValueError(f"{number}번째 줄: {e}") from None
        return records


def collect_events(data):
    """데이터 안의 이벤트(name·session 키를 가진 객체)를 모두 찾는다.

    전체 DB 내보내기({"events": {uid: {pushId: 이벤트}}}), events 노드만 내보낸 것,
    이벤트 목록(JSONL) 어느 형태든 받는다.
    """
    if isinstance(data, dict) and "events" in data:
        data = data["events"]
    found = []
    stack = [data]
    while stack:
        node = stack.pop()
        if isinstance(node, dict):
            if isinstance(node.get("name"), str) and "session" in node:
                found.append(node)
            else:
                stack.extend(node.values())
        elif isinstance(node, list):
            stack.extend(node)
    return found


NAME_PATTERN = re.compile(r"[a-z0-9_]+")


def validate_events(events: list):
    """DummyAnalytics 가 보내는 이벤트 형식인지 확인한다. 아니면 ValueError.

    이벤트 = {"name": 소문자·숫자·밑줄, "session": "S<숫자>", "time": 서버 타임스탬프(ms), 매개변수...}
    매개변수 값은 숫자·bool·문자열만.
    """
    if not events:
        raise ValueError("이벤트(name·session 을 가진 객체)를 찾지 못함")
    for e in events:
        problem = None
        if not NAME_PATTERN.fullmatch(e["name"]):
            problem = "name 형식이 다름"
        elif not (isinstance(e["session"], str) and e["session"][:1] == "S" and e["session"][1:].isdigit()):
            problem = "session 형식이 다름"
        elif not isinstance(e.get("time"), (int, float)) or isinstance(e.get("time"), bool):
            problem = "time(서버 타임스탬프)이 없거나 숫자가 아님"
        else:
            for key, value in e.items():
                if not NAME_PATTERN.fullmatch(key):
                    problem = f"매개변수 이름 {key!r} 형식이 다름"
                elif not isinstance(value, (str, int, float, bool)):
                    problem = f"매개변수 {key!r} 값이 숫자·bool·문자열이 아님"
                if problem:
                    break
        if problem:
            raise ValueError(f"이벤트 형식이 아님 ({problem}): {json.dumps(e, ensure_ascii=False)[:120]}")


ALL = "(전체 이벤트)"
ALL_STAGES = "(전체 스테이지)"
DEATH_EVENT = "player_die"
BOMB_EVENT = "player_bomb"
POSITION_EVENTS = (DEATH_EVENT, BOMB_EVENT)  # 위치 평면에 함께 그리는 이벤트
# 게임 화면 범위 (InGame: x ±8.9, y ±10)와 평면 그리기 배율
FIELD_X, FIELD_Y = 8.9, 10.0
FIELD_W, FIELD_H = FIELD_X * 2, FIELD_Y * 2
SCALE, PAD = 26, 14
DOT_COLOR, GAME_OVER_COLOR = "#ffb347", "#ff4d4d"
BOMB_COLOR, DEATH_BOMB_COLOR = "#5ad1ff", "#c77dff"  # 폭탄, 피격 직후 폭탄(after_hit)
FIELD_BG = "#1e1e24"
# 스테이지 타임라인 (seconds 는 스테이지 시작부터 잼). 모든 난이도·스테이지 데이터가 같음:
#   요정 구간: WaitForFirstEmenyFrame + 체인별 (적 수 × WaitForNextEmenyFrame) = 3600프레임, 끝나면 보스 생성
#   보스 스펠: 스펠마다 WaitForFirstBurstFrame 60프레임 대기 후 TimeLimit 3600프레임 (전부 타임아웃일 때 가장 긺)
FPS = 60
FAIRY_SECONDS = 3600 / FPS
SPELL_WAIT_SECONDS = 60 / FPS
SPELL_SECONDS = (3600 / FPS,) * 3  # 보스 스펠별 TimeLimit(초)
SPELL_COLORS = ("#4a6fa5", "#6a4c93", "#8a3b5c")
FAIRY_COLOR = "#3d7a4a"


def build_segments():
    """(이름, 시작 초, 끝 초, 색) 목록. 스펠 사이의 대기는 빈칸."""
    segments = [("요정", 0.0, FAIRY_SECONDS, FAIRY_COLOR)]
    t = FAIRY_SECONDS
    for i, length in enumerate(SPELL_SECONDS):
        t += SPELL_WAIT_SECONDS
        segments.append((f"스펠 {i + 1}", t, t + length, SPELL_COLORS[i % len(SPELL_COLORS)]))
        t += length
    return segments


SEGMENTS = build_segments()
TIMELINE_SECONDS = SEGMENTS[-1][2]  # 시간 막대 최대값 = 마지막 스펠 끝
FADE_SECONDS = 1.0  # 사망·폭탄 시각 ±1초 동안 점이 나타났다 사라짐
DOT_R = 5  # 점 반지름(픽셀)
PLAY_INTERVAL_MS = 33  # 자동 재생 갱신 간격 (약 30fps)
PLAY_SPEEDS = ("1x", "2x", "5x", "10x")


def blend(color: str, alpha: float) -> str:
    """배경색과 섞어 투명도를 흉내 낸다 (Canvas 는 알파를 지원하지 않음)."""
    fg = [int(color[i:i + 2], 16) for i in (1, 3, 5)]
    bg = [int(FIELD_BG[i:i + 2], 16) for i in (1, 3, 5)]
    return "#" + "".join(f"{round(b + (f - b) * alpha):02x}" for f, b in zip(fg, bg))
MAX_DISTINCT = 10  # 숫자 값 종류가 이보다 많으면 분포 대신 최소·평균·최대


def format_value(value):
    if isinstance(value, bool):
        return "true" if value else "false"
    if isinstance(value, float):
        return f"{value:g}"
    return str(value)


class App:
    def __init__(self, root: TkinterDnD.Tk):
        root.title("Firebase 이벤트 분석기")
        root.geometry("1280x900")

        self.drop_area = tk.Frame(root, relief="ridge", borderwidth=2, bg="#f0f0f0")
        self.drop_area.pack(fill="x", padx=10, pady=10)
        tk.Label(
            self.drop_area, text="여기에 JSON 파일을 끌어다 놓거나 선택", bg="#f0f0f0",
        ).pack(pady=(20, 6))
        tk.Button(self.drop_area, text="파일 선택...", command=self.choose_files).pack(pady=(0, 20))
        # 안쪽 글자·버튼 위에 놓아도 받도록 자식 위젯에도 등록
        for widget in (self.drop_area, *self.drop_area.winfo_children()):
            widget.drop_target_register(DND_FILES)
            widget.dnd_bind("<<Drop>>", self.on_drop)

        self.log = tk.Text(root, state="disabled", wrap="word", height=6)
        self.log.pack(fill="x", padx=10)

        # 이벤트 목록 왼쪽 위: 전체 요약 또는 이벤트 하나의 현황을 고르는 드롭다운
        bar = tk.Frame(root)
        bar.pack(fill="x", padx=10, pady=(10, 0))
        tk.Label(bar, text="보기:").pack(side="left")
        self.view = ttk.Combobox(bar, state="readonly", width=28, values=[ALL])
        self.view.set(ALL)
        self.view.pack(side="left", padx=(4, 0))
        self.view.bind("<<ComboboxSelected>>", lambda _: self.refresh_table())

        content = tk.Frame(root)
        content.pack(fill="both", expand=True, padx=10, pady=(4, 10))
        self.table = ttk.Treeview(content, columns=("a", "b", "c"), show="tree headings")
        self.table.column("#0", width=20, stretch=False)
        self.table.pack(side="left", fill="both", expand=True)

        # 위치 이벤트 전용: 스테이지 목록과 사망·폭탄 위치 평면 (player_die·player_bomb 을 고를 때만 보임)
        self.death_panel = tk.Frame(content)
        stage_bar = tk.Frame(self.death_panel)
        stage_bar.pack(fill="x")
        tk.Label(stage_bar, text="스테이지:").pack(side="left")
        self.stage = ttk.Combobox(stage_bar, state="readonly", width=22)
        self.stage.pack(side="left", padx=(4, 0))
        self.stage.bind("<<ComboboxSelected>>", lambda _: self.refresh_table())
        self.field = tk.Canvas(
            self.death_panel, width=FIELD_W * SCALE + 2 * PAD, height=FIELD_H * SCALE + 2 * PAD,
            bg=FIELD_BG, highlightthickness=0,
        )
        self.field.pack(pady=(6, 0))
        # 시간 막대: 스테이지 시작 후 초. 사망·폭탄 시각 ±1초의 점만 페이드로 보임
        self.time = tk.DoubleVar(value=0.0)
        self.time_label = tk.Label(self.death_panel, anchor="w")
        self.time_label.pack(fill="x", pady=(6, 0))
        self.scale = ttk.Scale(
            self.death_panel, from_=0, to=TIMELINE_SECONDS, variable=self.time,
            command=lambda _: self.draw_deaths(),
        )
        self.scale.pack(fill="x")
        # 재생 막대 밑 요정·보스 스펠 구간 띠
        self.spell_strip = tk.Canvas(self.death_panel, height=36, highlightthickness=0)
        self.spell_strip.pack(fill="x")
        self.spell_strip.bind("<Configure>", lambda _: self.spell_strip.after_idle(self.draw_spell_strip))
        self.scale.bind("<Configure>", lambda _: self.spell_strip.after_idle(self.draw_spell_strip), add="+")
        # 자동 재생: 재생/일시 정지 버튼과 배속
        play_bar = tk.Frame(self.death_panel)
        play_bar.pack(fill="x", pady=(4, 0))
        self.play_button = tk.Button(play_bar, text="▶ 재생", width=10, command=self.toggle_play)
        self.play_button.pack(side="left")
        tk.Label(play_bar, text="배속:").pack(side="left", padx=(10, 0))
        self.speed = ttk.Combobox(play_bar, state="readonly", width=5, values=PLAY_SPEEDS)
        self.speed.set(PLAY_SPEEDS[0])
        self.speed.pack(side="left", padx=(4, 0))
        self.play_job = None
        self.death_events = []
        legend = tk.Frame(self.death_panel)
        legend.pack(anchor="w", pady=(4, 0))
        for mark, color, text in (
            ("●", DOT_COLOR, "사망"), ("●", GAME_OVER_COLOR, "게임 오버"),
            ("◆", BOMB_COLOR, "폭탄"), ("◆", DEATH_BOMB_COLOR, "피격 직후 폭탄"), ("+", "#7fd4ff", "시작 위치 (0, -7)"),
        ):
            tk.Label(legend, text=mark, fg=color, bg=FIELD_BG).pack(side="left")
            tk.Label(legend, text=text, fg="#555").pack(side="left", padx=(2, 10))
        self.events = []
        self.log.tag_config("ok", foreground="#1a7f37")
        self.log.tag_config("fail", foreground="#cf222e")

    def on_drop(self, event):
        for raw in self.drop_area.tk.splitlist(event.data):
            self.handle(Path(raw))

    def choose_files(self):
        paths = filedialog.askopenfilenames(
            title="이벤트 파일 선택",
            filetypes=[("JSON", "*.json *.jsonl *.ndjson"), ("모든 파일", "*.*")],
        )
        for raw in paths:
            self.handle(Path(raw))

    def handle(self, path: Path):
        try:
            data = parse_file(path)
        except Exception as e:  # 읽기·인코딩·파싱 오류 모두 실패로 표시
            self.write(f"[실패] {path.name}: {e}\n", "fail")
            return
        events = collect_events(data)
        try:
            validate_events(events)
        except ValueError as e:  # 파싱은 됐지만 이 프로그램이 다루는 이벤트 데이터가 아님
            self.write(f"[거부] {path.name}: {e}\n", "fail")
            return
        count = f" ({len(data)}개 항목)" if isinstance(data, (list, dict)) else ""
        self.write(f"[성공] {path.name}{count}\n", "ok")
        self.show_summary(path.name, events)

    def show_summary(self, file_name: str, events: list):
        self.events = events
        names = Counter(e["name"] for e in events)
        self.view.config(values=[ALL, *(name for name, _ in names.most_common())])
        self.view.set(ALL)
        self.refresh_table()
        self.write(f"    {file_name}: 이벤트 {len(events)}개, {len(names)}종류\n", "ok")

    def set_columns(self, *titles):
        for col, title in zip(("a", "b", "c"), titles):
            self.table.heading(col, text=title)
            self.table.column(col, width=220 if col == "a" else 140, anchor="w" if col != "c" else "e")
        self.table.delete(*self.table.get_children())

    def refresh_table(self):
        selected = self.view.get()
        if selected in POSITION_EVENTS:
            self.death_panel.pack(side="left", fill="y", padx=(10, 0))
            self.update_stage_list()
        else:
            self.death_panel.pack_forget()
            self.stop_play()
        if selected == ALL:
            self.show_all()
        else:
            self.show_event(selected)

    def update_stage_list(self):
        """사망·폭탄 이벤트의 스테이지 목록. 이전에 고른 스테이지가 남아 있으면 유지."""
        deaths = Counter(e.get("stage") for e in self.events if e["name"] == DEATH_EVENT)
        bombs = Counter(e.get("stage") for e in self.events if e["name"] == BOMB_EVENT)
        keys = set(deaths) | set(bombs)
        stages = sorted((k for k in keys if isinstance(k, (int, float))), key=float)

        def count(d, b):
            return f"(사망 {d} · 폭탄 {b})"

        labels = [f"{ALL_STAGES} {count(sum(deaths.values()), sum(bombs.values()))}"]
        labels += [f"스테이지 {format_value(k)} {count(deaths[k], bombs[k])}" for k in stages]
        if None in keys:
            labels.append(f"스테이지 없음 {count(deaths[None], bombs[None])}")
        current = self.stage.get().split(" (")[0]
        self.stage.config(values=labels)
        self.stage.set(next((l for l in labels if l.split(" (")[0] == current), labels[0]))

    def selected_stage(self):
        """고른 스테이지 값. 전체면 ALL_STAGES, 스테이지 없음이면 None."""
        label = self.stage.get()
        if label.startswith(ALL_STAGES) or not label:
            return ALL_STAGES
        if label.startswith("스테이지 없음"):
            return None
        return float(label.split()[1])

    def stage_filter(self, events: list):
        stage = self.selected_stage()
        if stage == ALL_STAGES:
            return events
        if stage is None:
            return [e for e in events if "stage" not in e]
        return [e for e in events if isinstance(e.get("stage"), (int, float)) and float(e["stage"]) == stage]

    def draw_spell_strip(self):
        """요정·스펠 구간을 재생 막대의 눈금 위치에 맞춰 그린다. 아래에 구간 시작 초."""
        c = self.spell_strip
        c.delete("all")
        start_px = self.scale.coords(0)[0]
        end_px = self.scale.coords(TIMELINE_SECONDS)[0]
        if end_px <= start_px:  # 아직 배치 전
            return
        px_per_sec = (end_px - start_px) / TIMELINE_SECONDS
        for name, start, end, color in SEGMENTS:
            x0, x1 = start_px + start * px_per_sec, start_px + end * px_per_sec
            c.create_rectangle(x0, 2, x1, 18, fill=color, outline="white")
            c.create_text((x0 + x1) / 2, 10, text=name, fill="white")
            c.create_text(x0, 28, text=f"{start:g}", fill="#555", anchor="w" if start == 0 else "center")
        c.create_text(end_px, 28, text=f"{TIMELINE_SECONDS:g}초", fill="#555", anchor="e")

    def toggle_play(self):
        if self.play_job is not None:
            self.stop_play()
            return
        if self.time.get() >= TIMELINE_SECONDS:  # 끝에서 누르면 처음부터
            self.time.set(0.0)
        self.play_button.config(text="❚❚ 일시 정지")
        self.last_tick = time.perf_counter()
        self.play_job = self.field.after(PLAY_INTERVAL_MS, self.play_step)

    def stop_play(self):
        if self.play_job is not None:
            self.field.after_cancel(self.play_job)
            self.play_job = None
        self.play_button.config(text="▶ 재생")

    def play_step(self):
        # 타이머가 늦게 불려도 배속이 맞도록, 지난 호출 이후 실제로 흐른 시간만큼 진행
        tick = time.perf_counter()
        elapsed, self.last_tick = tick - self.last_tick, tick
        speed = float(self.speed.get().rstrip("x"))
        now = min(TIMELINE_SECONDS, self.time.get() + elapsed * speed)
        self.time.set(now)
        self.draw_deaths()
        if now >= TIMELINE_SECONDS:
            self.play_job = None
            self.stop_play()
        else:
            self.play_job = self.field.after(PLAY_INTERVAL_MS, self.play_step)

    def draw_deaths(self, events: list = None):
        """게임 화면 좌표(가운데 0, 위가 +y)의 사망(●)·폭탄(◆) 위치를 그린다. 시간 막대 시각 ±1초의 것만 페이드로."""
        if events is not None:
            self.death_events = events
        events = self.death_events
        now = self.time.get()
        self.time_label.config(text=f"시간: {now:5.1f}초 / {TIMELINE_SECONDS:g}초")
        c = self.field
        c.delete("all")

        def to_canvas(x, y):
            return PAD + (x + FIELD_X) * SCALE, PAD + (FIELD_Y - y) * SCALE

        x0, y0 = to_canvas(-FIELD_X, FIELD_Y)
        x1, y1 = to_canvas(FIELD_X, -FIELD_Y)
        c.create_rectangle(x0, y0, x1, y1, outline="#666")
        cx, cy = to_canvas(0, 0)
        c.create_line(cx, y0, cx, y1, fill="#333", dash=(2, 4))
        c.create_line(x0, cy, x1, cy, fill="#333", dash=(2, 4))
        sx, sy = to_canvas(0, -7)
        c.create_text(sx, sy, text="+", fill="#7fd4ff", font=("", 12, "bold"))

        shown = Counter()
        for e in events:
            x, y = e.get("x"), e.get("y")
            if not all(isinstance(v, (int, float)) and not isinstance(v, bool) for v in (x, y)):
                continue
            seconds = e.get("seconds")
            if not isinstance(seconds, (int, float)) or isinstance(seconds, bool):
                continue
            alpha = 1 - abs(now - seconds) / FADE_SECONDS
            if alpha <= 0:
                continue
            px, py = to_canvas(max(-FIELD_X, min(FIELD_X, x)), max(-FIELD_Y, min(FIELD_Y, y)))
            if e["name"] == BOMB_EVENT:
                color = blend(DEATH_BOMB_COLOR if e.get("after_hit") is True else BOMB_COLOR, alpha)
                r = DOT_R + 1
                c.create_polygon(px, py - r, px + r, py, px, py + r, px - r, py, fill=color, outline="")
            else:
                color = blend(GAME_OVER_COLOR if e.get("game_over") is True else DOT_COLOR, alpha)
                c.create_oval(px - DOT_R, py - DOT_R, px + DOT_R, py + DOT_R, fill=color, outline="")
            shown[e["name"]] += 1
        c.create_text(
            x0 + 4, y0 + 4, text=f"사망 {shown[DEATH_EVENT]} · 폭탄 {shown[BOMB_EVENT]}", fill="#aaa", anchor="nw",
        )

    def show_all(self):
        """이벤트 이름별 횟수와 세션 수."""
        self.set_columns("이벤트", "세션 수", "횟수")
        counts = Counter(e["name"] for e in self.events)
        sessions = defaultdict(set)
        for e in self.events:
            sessions[e["name"]].add(e.get("session"))
        for name, n in counts.most_common():
            self.table.insert("", "end", values=(name, len(sessions[name]), n))
        self.table.insert("", "end", values=("(합계)", len({e.get("session") for e in self.events}), len(self.events)))

    def show_event(self, name: str):
        """이벤트 하나의 매개변수별 값 분포. 값 종류가 많은 숫자는 최소·평균·최대로."""
        self.set_columns("매개변수", "값", "횟수")
        events = [e for e in self.events if e["name"] == name]
        if name in POSITION_EVENTS:
            events = self.stage_filter(events)
            # 평면에는 사망·폭탄을 함께 그림
            self.draw_deaths(self.stage_filter([e for e in self.events if e["name"] in POSITION_EVENTS]))
        sessions = {e.get("session") for e in events}
        self.table.insert("", "end", values=("(전체)", f"세션 {len(sessions)}개", len(events)))
        keys = sorted({k for e in events for k in e} - {"name", "session", "time"})
        for key in keys:
            values = [e[key] for e in events if key in e]
            numbers = [v for v in values if isinstance(v, (int, float)) and not isinstance(v, bool)]
            parent = self.table.insert("", "end", values=(key, "", len(values)), open=True)
            if len(numbers) == len(values) and len(set(numbers)) > MAX_DISTINCT:
                summary = f"최소 {min(numbers):g} / 평균 {sum(numbers) / len(numbers):.3g} / 최대 {max(numbers):g}"
                self.table.insert(parent, "end", values=("", summary, len(numbers)))
                continue
            for value, n in Counter(map(format_value, values)).most_common():
                self.table.insert(parent, "end", values=("", value, f"{n} ({n / len(values):.0%})"))

    def write(self, message: str, tag: str):
        self.log.config(state="normal")
        self.log.insert("end", message, tag)
        self.log.see("end")
        self.log.config(state="disabled")


if __name__ == "__main__":
    root = TkinterDnD.Tk()
    App(root)
    root.mainloop()

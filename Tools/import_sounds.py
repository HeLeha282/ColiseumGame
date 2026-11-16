# Раскладывает сгенерированные звуки, реплики и музыку по папкам игры и обновляет субтитры.
# Запуск из корня репозитория: python Tools/import_sounds.py
#
# 1. Берёт все .mp3/.wav/.ogg из папки «звуки для игры» и переносит (git mv) в Assets/_Project/Audio/...:
#    звуки — в SFX/<Папка> по разделам части 1 AUDIO_PROMPTS.md, реплики — в Voice/<Персонаж> по колонке «Кто»,
#    music_* — в Music. Файл с тем же именем в игре заменяется новым.
# 2. Пишет Assets/_Project/Resources/Audio/VoiceLines.txt — тексты всех реплик (субтитры; без [тегов]).
#    Реплики, для которых ещё нет файла, игра покажет только субтитром.
import os, re, shutil, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
DROP = os.path.join(ROOT, "звуки для игры")
AUDIO = os.path.join(ROOT, "Assets", "_Project", "Audio")
LINES = os.path.join(ROOT, "Assets", "_Project", "Resources", "Audio", "VoiceLines.txt")
md = open(os.path.join(ROOT, "ArtSource", "Audio", "AUDIO_PROMPTS.md"), encoding="utf-8").read()
part1, rest = md.split("## Часть 2", 1)
part2 = rest.split("## Часть 3", 1)[0]

WHO = {"Рэн": "Hero", "Янус": "Janus", "Глашатай": "Announcer", "Минотавр": "Minotaur", "Цербер": "Cerberus",
       "Гидра": "Hydra", "Медуза": "Medusa", "Королева": "HarpyQueen", "Титан": "Titan"}


def cells(line):
    return [c.strip() for c in line.strip().strip("|").split("|")]


def is_row(line):
    return line.startswith("|") and not line.startswith("|--") and not line.startswith("| Файл")


# ---- звуки: имя → папка
sfx = {}
folder = None
for line in part1.splitlines():
    m = re.match(r"### \d\.\d .+?\(`Audio/SFX/(\w+)/`\)", line)
    if m:
        folder = m.group(1)
    elif folder and is_row(line):
        name = re.sub(r"_01\.\.\d+$", "", cells(line)[0])
        sfx[name] = folder

# ---- реплики: имя → (персонаж, текст)
voice = {}
for line in part2.splitlines():
    if not is_row(line):
        continue
    c = cells(line)
    if len(c) < 3 or c[1] not in WHO:
        continue
    voice[c[0]] = (WHO[c[1]], c[-1])


def subtitle(text):
    t = re.sub(r"(\w)\s*(?:\[[^\]]*\]\s*)+(?=[А-ЯЁA-Z])", r"\1. ", text)  # «ОБРАТНО[angry] У» → «ОБРАТНО. У»
    t = re.sub(r"\[[^\]]*\]", " ", t)                       # [теги] не показываем
    t = re.sub(r"(\w)(?:-\1)+", r"\1", t, flags=re.I)       # «Бо-о-оги» → «Боги»
    t = re.sub(r"[!?]{3,}", lambda m: "?!" if "?" in m.group() else "!", t)  # «!!!!?» → «?!»
    return re.sub(r"\s+", " ", t).strip()


def target(name):
    base = re.sub(r"_\d\d$", "", name)
    if name.startswith("music_"):
        return "Music"
    if name in voice:
        return "Voice/" + voice[name][0]
    for key in (name, base):
        if key in sfx:
            return "SFX/" + sfx[key]
    return None


moved, unknown = [], []
if os.path.isdir(DROP):
    for f in sorted(os.listdir(DROP)):
        stem, ext = os.path.splitext(f)
        if ext.lower() not in (".mp3", ".wav", ".ogg"):
            continue
        t = target(stem)
        if t is None:
            unknown.append(f)
            continue
        dst_dir = os.path.join(AUDIO, *t.split("/"))
        os.makedirs(dst_dir, exist_ok=True)
        src, dst = os.path.join(DROP, f), os.path.join(dst_dir, f)
        if os.path.exists(dst):
            os.remove(dst)
            subprocess.run(["git", "rm", "-q", "--cached", "--ignore-unmatch", os.path.relpath(dst, ROOT)], cwd=ROOT)
        r = subprocess.run(["git", "mv", "-f", os.path.relpath(src, ROOT), os.path.relpath(dst, ROOT)], cwd=ROOT,
                           capture_output=True)
        if r.returncode != 0:  # файл не в git — просто переносим
            shutil.move(src, dst)
        moved.append(f"{t}/{f}")

os.makedirs(os.path.dirname(LINES), exist_ok=True)
with open(LINES, "w", encoding="utf-8", newline="\n") as out:
    out.write("# Автоматически из ArtSource/Audio/AUDIO_PROMPTS.md (python Tools/import_sounds.py): имя<TAB>персонаж<TAB>субтитр\n")
    for name, (who, text) in voice.items():
        out.write(f"{name}\t{who}\t{subtitle(text)}\n")

for m in moved:
    print("  ->", m)
print(f"Перенесено: {len(moved)}; реплик в субтитрах: {len(voice)}")
if unknown:
    print("Не нашёл в AUDIO_PROMPTS.md (оставил в папке):", ", ".join(unknown))
    sys.exit(1)

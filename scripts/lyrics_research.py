#!/usr/bin/env python3
"""Brief 07 research: LRCLIB coverage and word-timing accuracy. Standard library only.

    python3 scripts/lyrics_research.py coverage songs.txt
        songs.txt has one "Artist - Title" per line, optionally " - 213" for the
        duration in seconds. Reports which songs have line-synced and word-synced
        lyrics on LRCLIB. Lines of tab-separated Artist, Title, Album and seconds
        (as Spotify reports them) get the exact lookups the app would make.

    python3 scripts/lyrics_research.py interpolation ID [ID ...]
        For LRCLIB records with real word timings, estimates word times from line
        times alone (what LRC-only songs would need) and reports the error.

Prints counts and timings only, never lyric text.
"""
import json
import re
import statistics
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

USER_AGENT = "Cadence/0.1 (personal macOS music player; lyrics research)"
BASE = "https://lrclib.net"
_last_request = 0.0


def request(path, **params):
    """GET a JSON endpoint: one request at a time, 300 ms apart, honoring Retry-After."""
    global _last_request
    url = BASE + path + ("?" + urllib.parse.urlencode(params) if params else "")
    for _ in range(5):
        time.sleep(max(0.0, 0.3 - (time.monotonic() - _last_request)))
        _last_request = time.monotonic()
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": USER_AGENT}), timeout=20) as response:
                return json.load(response)
        except urllib.error.HTTPError as error:
            if error.code == 404:
                return None
            if error.code in (429, 503):
                time.sleep(float(error.headers.get("Retry-After", "2")) * 1.2)
                continue
            raise
    raise RuntimeError(f"gave up on {url}")


# MARK: Lyricsfile parsing

class LyricsfileError(ValueError):
    pass


YAML_ESCAPES = {
    "0": "\0", "a": "\a", "b": "\b", "t": "\t", "\t": "\t", "n": "\n", "v": "\v", "f": "\f",
    "r": "\r", "e": "\x1b", " ": " ", '"': '"', "/": "/", "\\": "\\", "N": "\x85", "_": "\xa0",
    "L": "\u2028", "P": "\u2029",
}


def unescape_double_quoted(body):
    """YAML double-quoted escapes, including \\xNN, \\uNNNN and \\UNNNNNNNN."""
    out, index = [], 0
    while index < len(body):
        char = body[index]
        if char != "\\":
            out.append(char)
            index += 1
            continue
        escape = body[index + 1 : index + 2]
        if escape in YAML_ESCAPES:
            out.append(YAML_ESCAPES[escape])
            index += 2
        elif escape in ("x", "u", "U"):
            length = {"x": 2, "u": 4, "U": 8}[escape]
            digits = body[index + 2 : index + 2 + length]
            if len(digits) != length or not re.fullmatch(r"[0-9a-fA-F]+", digits):
                raise LyricsfileError("bad hex escape")
            out.append(chr(int(digits, 16)))
            index += 2 + length
        else:
            raise LyricsfileError(f"unknown escape \\{escape}")
    # Rejoin UTF-16 surrogate pairs written as two \\u escapes.
    return "".join(out).encode("utf-16", "surrogatepass").decode("utf-16")


def parse_scalar(text):
    text = text.strip()
    if text.startswith("'"):
        if not text.endswith("'") or len(text) < 2:
            raise LyricsfileError("unterminated single-quoted string")
        return text[1:-1].replace("''", "'")
    if text.startswith('"'):
        if not text.endswith('"') or len(text) < 2:
            raise LyricsfileError("unterminated double-quoted string")
        return unescape_double_quoted(text[1:-1])
    if text[:1] in ("[", "{", "&", "*", "!") or text in ("|", ">", "|-", ">-"):
        raise LyricsfileError(f"unsupported YAML construct: {text[:1]}")
    return re.sub(r"\s+#.*$", "", text)


def parse_lyricsfile(document):
    """Parses the block-style YAML subset LRCLIB's Lyricsfiles use: nested mappings
    and sequences of plain or quoted scalars. Raises LyricsfileError on anything else,
    so the caller can fall back to the LRC. A reference for the Swift version.

    Some Lyricsfiles are stored as JSON (valid YAML too); those go to a JSON parser."""
    if document.lstrip().startswith("{"):
        try:
            return json.loads(document)
        except json.JSONDecodeError as error:
            raise LyricsfileError(f"bad JSON Lyricsfile: {error}") from None
    rows = []
    for raw in document.splitlines():
        if not raw.strip() or raw.lstrip().startswith("#") or raw.strip() == "---":
            continue
        if "\t" in raw[: len(raw) - len(raw.lstrip())]:
            raise LyricsfileError("tab indentation")
        rows.append((len(raw) - len(raw.lstrip(" ")), raw.strip()))

    position = 0

    def block(indent):
        nonlocal position
        if position >= len(rows):
            return None
        row_indent, content = rows[position]
        if content.startswith("- ") or content == "-":
            items = []
            while position < len(rows) and rows[position][0] == row_indent and (rows[position][1].startswith("- ") or rows[position][1] == "-"):
                rest = rows[position][1][2:].strip()
                if not rest:
                    position += 1
                    items.append(block(row_indent + 1))
                elif re.match(r"^[^'\"\s][^:]*:(\s|$)", rest):
                    # "- key: value": a mapping whose first key shares the dash's line.
                    rows[position] = (row_indent + 2, rest)
                    items.append(mapping(row_indent + 2))
                else:
                    position += 1
                    items.append(parse_scalar(rest))
            return items
        return mapping(row_indent)

    def mapping(indent):
        nonlocal position
        result = {}
        while position < len(rows) and rows[position][0] == indent and not rows[position][1].startswith("- "):
            match = re.match(r"^([^'\"\s][^:]*|'[^']*'|\"[^\"]*\"):(?:\s+(.*))?$", rows[position][1])
            if not match:
                raise LyricsfileError(f"not a key: value line at row {position}")
            key, value = parse_scalar(match.group(1)), match.group(2)
            position += 1
            if value is None or value == "":
                if position < len(rows) and (rows[position][0] > indent or (rows[position][0] == indent and rows[position][1].startswith("- "))):
                    result[key] = block(rows[position][0])
                else:
                    result[key] = None
            elif value in ("|", ">", "|-", ">-", "|+", ">+"):
                # Block scalar (e.g. plain lyrics): keep it as text, it isn't timing data.
                lines = []
                while position < len(rows) and rows[position][0] > indent:
                    lines.append(rows[position][1])
                    position += 1
                result[key] = "\n".join(lines)
            else:
                result[key] = parse_scalar(value)
        return result

    root = block(0)
    if position != len(rows) or not isinstance(root, dict):
        raise LyricsfileError("unexpected structure")
    return root


def timed_lines(lyricsfile):
    """[(start_ms, end_ms or None, [(word_start_ms, word_text), ...]), ...]"""
    lines = []
    for line in lyricsfile.get("lines") or []:
        words = [(int(word["start_ms"]), str(word.get("text") or "")) for word in line.get("words") or []]
        end = line.get("end_ms")
        lines.append((int(line["start_ms"]), int(end) if end not in (None, "") else None, words))
    return lines


# MARK: Coverage

def normalize(text):
    text = re.sub(r"\(.*?\)|\[.*?\]| - .*$", "", text.lower())
    return re.sub(r"[^\w]+", " ", text).strip()


def clean_title(title):
    """Spotify's title without featured-artist and remaster tags, which LRCLIB often omits."""
    title = re.sub(r"\s*[(\[](feat\.?|ft\.?|with) [^)\]]*[)\]]", "", title, flags=re.I)
    title = re.sub(r"\s*[(\[](\d{4}\s+)?remaster(ed)?[^)\]]*[)\]]", "", title, flags=re.I)
    title = re.sub(r"\s*[-–]\s*(\d{4}\s+)?remaster(ed)?.*$", "", title, flags=re.I)
    return title.strip()


def lookup(artist, title, album, duration):
    """The lookups the app would make: an exact match on title, artist, album and
    duration (Spotify's title, then the cleaned one), then a search for a version
    within ±2 s, for word sync or if the exact match failed. At most 3 requests.
    Returns (has any lyrics, has line sync, has word sync)."""
    record = None
    for name in dict.fromkeys([title, clean_title(title)]):
        record = request("/api/get", track_name=name, artist_name=artist, album_name=album, duration=round(duration))
        if record:
            break
    if record and record.get("hasWordSync"):
        return True, True, True
    candidates = [
        c for c in request("/api/v2/search", track_name=clean_title(title), artist_name=artist) or []
        # Some results have no duration; without one there's no telling it's the same recording.
        if c.get("duration") is not None and abs(c["duration"] - duration) <= 2
        and normalize(c["trackName"]) == normalize(clean_title(title))
    ]
    found = bool(record and (record.get("plainLyrics") or record.get("instrumental"))) or any(
        c["hasPlainLyrics"] or c["hasSyncedLyrics"] or c["instrumental"] for c in candidates)
    line = bool(record and record.get("syncedLyrics")) or any(c["hasSyncedLyrics"] for c in candidates)
    return found, line, any(c["hasWordSync"] for c in candidates)


def coverage(path):
    songs = [line.rstrip("\n") for line in open(path, encoding="utf-8") if line.strip() and not line.startswith("#")]
    totals = {"found": 0, "synced": 0, "word": 0}
    print(f"{'#':>2}  {'found':5}  {'line':4}  {'word':4}  song")
    for number, song in enumerate(songs, 1):
        if "\t" in song:
            artist, title, album, seconds = [field.strip() for field in song.split("\t")[:4]]
            found, synced, word = lookup(artist, title, album, float(seconds))
            totals["found"] += found
            totals["synced"] += synced
            totals["word"] += word
            mark = lambda flag: "yes" if flag else "-"
            print(f"{number:>2}  {mark(found):5}  {mark(synced):4}  {mark(word):4}  {artist} - {title}")
            continue
        parts = [part.strip() for part in song.split(" - ")]
        artist, title = parts[0], parts[1]
        duration = float(parts[2]) if len(parts) > 2 else None
        results = request("/api/v2/search", track_name=title, artist_name=artist) or []
        matches = [
            r for r in results
            if normalize(r["trackName"]) == normalize(title)
            and normalize(artist).split()[0] in normalize(r["artistName"])
            and (duration is None or (r.get("duration") is not None and abs(r["duration"] - duration) <= 2))
        ]
        found = bool(matches)
        synced = any(r["hasSyncedLyrics"] for r in matches)
        word = any(r["hasWordSync"] for r in matches)
        totals["found"] += found
        totals["synced"] += synced
        totals["word"] += word
        mark = lambda flag: "yes" if flag else "-"
        print(f"{number:>2}  {mark(found):5}  {mark(synced):4}  {mark(word):4}  {artist} - {title}")
    count = len(songs)
    print(f"\nfound {totals['found']}/{count}, line-synced {totals['synced']}/{count}, word-synced {totals['word']}/{count}")


# MARK: Interpolation

def syllables(word):
    return max(1, len(re.findall(r"[aeiouyàáâäèéêëìíîïòóôöùúûü]+", word.lower())))


def estimate(lines, weight, use_true_end):
    """Word start estimates from line timing only. LRC has just line starts, so a
    line's end is the next line's start unless use_true_end."""
    estimates = []
    for index, (start, end, words) in enumerate(lines):
        if not words:
            continue
        next_start = lines[index + 1][0] if index + 1 < len(lines) else None
        if use_true_end and end is not None:
            stop = end
        else:
            stop = next_start if next_start is not None else (end or start + 3000)
        weights = [weight(text) for _, text in words]
        total = sum(weights) or 1
        elapsed = 0.0
        for (_, _), w in zip(words, weights):
            estimates.append(start + (stop - start) * elapsed / total)
            elapsed += w
    return estimates


def interpolation(ids):
    methods = {
        "even split": lambda text: 1,
        "by characters": lambda text: max(1, len(text.strip())),
        "by syllables": syllables,
    }
    for record_id in ids:
        record = request(f"/api/get/{record_id}")
        if not record or not record.get("hasWordSync"):
            print(f"{record_id}: no word-synced lyrics")
            continue
        lines = timed_lines(parse_lyricsfile(record["lyricsfile"]))
        actual = [word_start for _, _, words in lines for word_start, _ in words]
        # The first word of a line is pinned to the line start; score the words after it.
        later = [i for i, (line_index, word_index) in enumerate(
            (li, wi) for li, (_, _, words) in enumerate(lines) for wi in range(len(words))) if word_index > 0]
        print(f"\n{record['trackName']} - {record['artistName']} ({record_id}): {len(lines)} lines, {len(actual)} words")
        print(f"  {'method':16} {'line end':10} {'median':>8} {'mean':>8} {'≤100 ms':>8} {'≤250 ms':>8}")
        for name, weight in methods.items():
            for use_true_end in (False, True):
                guess = estimate(lines, weight, use_true_end)
                errors = [abs(guess[i] - actual[i]) for i in later]
                within = lambda limit: 100 * sum(e <= limit for e in errors) / len(errors)
                label = "true end" if use_true_end else "next line"
                print(f"  {name:16} {label:10} {statistics.median(errors):7.0f}ms {statistics.mean(errors):7.0f}ms {within(100):7.0f}% {within(250):7.0f}%")


if __name__ == "__main__":
    if len(sys.argv) < 3 or sys.argv[1] not in ("coverage", "interpolation"):
        sys.exit(__doc__)
    if sys.argv[1] == "coverage":
        coverage(sys.argv[2])
    else:
        interpolation(sys.argv[2:])

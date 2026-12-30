#!/usr/bin/env python3
"""Fills RepopulateTheWasteland/Bonds/Locale/<code>.json with the bond talk in Kenshi's nine languages and Ukrainian (docs/repopulate-the-wasteland.md
"Languages"), through Claude's Message Batches API.

Only lines without a translation are sent, so a rerun after new arcs translates just the new ones, and a translation of a line the mod no
longer has is dropped. Needs Python 3.10+ and the anthropic package (pip install anthropic), signed in with `ant auth login` or with
ANTHROPIC_API_KEY set.

  python tools/translate-bond-lines.py estimate     what is missing per language and a rough cost; sends nothing
  python tools/translate-bond-lines.py run          sends the missing lines as one batch, waits for it and writes the files
  python tools/translate-bond-lines.py collect      writes the files from a batch already sent (after run was stopped while it waited)

Options: --languages de_DE,ja_JP (default all ten), --chunk 120 (lines a request), --model, --effort.
"""

import argparse
import json
import pathlib
import re
import sys
import time

ROOT = pathlib.Path(__file__).resolve().parent.parent
DATA = ROOT / "RepopulateTheWasteland" / "Bonds" / "Data"
LOCALE = ROOT / "RepopulateTheWasteland" / "Bonds" / "Locale"
STATE = ROOT / ".bond-translate.json"

LANGUAGES = {
    "de_DE": "German", "es_ES": "Spanish (Spain)", "fr_FR": "French", "it_IT": "Italian", "ja_JP": "Japanese",
    "ko_KR": "Korean", "pt_BR": "Brazilian Portuguese", "ru_RU": "Russian", "uk_UA": "Ukrainian", "zh_CN": "Simplified Chinese",
}

# The words the mod's menus already use, so the talk matches them.
GLOSSARY = {
    "de_DE": "Greenlander, Scorchlander, Shek, Hive, Skelett (Skeleton). Hive speakers say 'Dieser hier' for 'this one'.",
    "es_ES": "Greenlander, Scorchlander, Shek, Hive, Esqueleto (Skeleton). Hive speakers say 'Este' for 'this one'.",
    "fr_FR": "Greenlander, Scorchlander, Shek, Hive, Squelette (Skeleton). Hive speakers say 'Celui ci' for 'this one'.",
    "it_IT": "Greenlander, Scorchlander, Shek, Hive, Scheletro (Skeleton). Hive speakers say 'Questo qui' for 'this one'.",
    "ja_JP": "グリーンランダー, スコーチランダー, シェク, ハイヴ, スケルトン. Hive speakers say 'この者' for 'this one'.",
    "ko_KR": "그린랜더, 스코치랜더, 셰크, 하이브, 스켈레톤. Hive speakers say '이 몸' for 'this one'.",
    "pt_BR": "Greenlander, Scorchlander, Shek, Hive, Esqueleto (Skeleton). Hive speakers say 'Este aqui' for 'this one'.",
    "ru_RU": "гринлендер, скорчлендер, шек, Улей (Hive), скелет. Hive speakers say 'Этот' for 'this one'.",
    "uk_UA": "зеленоземець, мешканець Випалених земель, шек, вуликівець (Hive), скелет. Hive speakers say 'Цей' for 'this one'. "
             "Apostrophe ', quotes \"\" (the fonts lack ʼ « »), no dashes: write 'X це Y'.",
    "zh_CN": "绿地人, 焦土人, 沙克人, 蜂巢人, 骷髅. Hive speakers say '此身' for 'this one'.",
}

FORBIDDEN = re.compile("[\u2013\u2014;\uff1b]")

SCHEMA = {
    "type": "object",
    "properties": {
        "lines": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {"id": {"type": "integer"}, "text": {"type": "string"}},
                "required": ["id", "text"],
                "additionalProperties": False,
            },
        }
    },
    "required": ["lines"],
    "additionalProperties": False,
}


def system_prompt(code):
    return (
        f"You translate spoken dialogue for a Kenshi mod into {LANGUAGES[code]}. Kenshi is a bleak, sword-and-sandals post-apocalyptic "
        "world: two squadmates who are growing close talk while they travel, fight, rest and share a bed. Each request is a run of lines "
        "from one conversation file, in order, with who says each (A or B, and their personality or race).\n"
        "Rules:\n"
        "- Write natural speech that a person would say aloud, as in a good novel in that language. Keep each speaker's voice, humour and "
        "bluntness. Keep lines about as short as the English.\n"
        "- Never use an em dash, an en dash or a semicolon (including the full-width one). Use commas, full stops or a new sentence.\n"
        "- Keep character names, faction names and place names as the English writes them unless Kenshi's own translation into that "
        "language has a well-known form.\n"
        "- Lines marked (Hive voice) are said by a hiver, who calls themself 'this one' in the third person. Keep that voice.\n"
        f"- Use these words for the races and the Hive voice: {GLOSSARY[code]}\n"
        "- Translate every line you are given, one result per id, and nothing else."
    )


def read_files():
    """Every conversation file as (name, speakers, lines), each line (text, speaker, is_hive)."""
    files = []
    for path in sorted(DATA.rglob("*.json")):
        data = json.loads(path.read_text(encoding="utf-8"))
        names = data.get("pair") or data.get("races") or []
        lines = []
        collect(data, lines)
        files.append((path.relative_to(DATA).as_posix(), names, lines))
    return files


def collect(node, lines):
    if isinstance(node, dict):
        if "s" in node and "t" in node:
            lines.append((node["t"], node["s"], False))
            if node.get("hive"):
                lines.append((node["hive"], node["s"], True))
            return
        for value in node.values():
            collect(value, lines)
    elif isinstance(node, list):
        for value in node:
            collect(value, lines)


def load(code):
    path = LOCALE / f"{code}.json"
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}


def missing_chunks(files, code, done, size):
    """The lines still to translate for one language, in chunks that stay within one file."""
    seen, chunks = set(done), []
    for name, names, lines in files:
        todo = []
        for text, speaker, hive in lines:
            if text in seen:
                continue
            seen.add(text)
            todo.append((text, speaker, hive))
        for start in range(0, len(todo), size):
            chunks.append((name, names, todo[start:start + size]))
    return chunks


def prompt(name, names, lines):
    who = {"A": names[0] if names else "A", "B": names[1] if len(names) > 1 else (names[0] if names else "B")}
    rows = [f"File {name}. A is {who['A']}, B is {who['B']}."]
    for i, (text, speaker, hive) in enumerate(lines):
        rows.append(f"{i}. {speaker}{' (Hive voice)' if hive else ''}: {text}")
    return "\n".join(rows)


def requests(files, codes, size, model, effort):
    plan, reqs = {}, []
    for code in codes:
        for n, (name, names, lines) in enumerate(missing_chunks(files, code, load(code), size)):
            cid = f"{code}-{n}"
            plan[cid] = [text for text, _, _ in lines]
            reqs.append({
                "custom_id": cid,
                "params": {
                    "model": model,
                    "max_tokens": 32000,
                    "output_config": {"effort": effort, "format": {"type": "json_schema", "schema": SCHEMA}},
                    "system": system_prompt(code),
                    "messages": [{"role": "user", "content": prompt(name, names, lines)}],
                },
            })
    return plan, reqs


def estimate(files, codes, size):
    total_lines = total_words = 0
    for code in codes:
        chunks = missing_chunks(files, code, load(code), size)
        lines = sum(len(c[2]) for c in chunks)
        words = sum(len(t.split()) for c in chunks for t, _, _ in c[2])
        total_lines += lines
        total_words += words
        print(f"{code}: {lines} lines to translate in {len(chunks)} requests")
    # Rough: 1.4 tokens a word in, 2.5 out (non-Latin scripts run longer), 600 tokens of rules a request, thinking about as much as the
    # output; Batches API price of the default model ($2 in, $10 out per million tokens).
    requests_n = sum(len(missing_chunks(files, c, load(c), size)) for c in codes)
    tokens_in = total_words * 1.6 + requests_n * 700
    tokens_out = total_words * 2.5 * 2
    print(f"{total_lines} lines, {total_words} words: about ${tokens_in / 1e6 * 2 + tokens_out / 1e6 * 10:.0f} at batch prices")


def submit(client, plan, reqs):
    batch = client.messages.batches.create(requests=reqs)
    STATE.write_text(json.dumps({"batch": batch.id, "plan": plan}, ensure_ascii=False), encoding="utf-8")
    print(f"Sent batch {batch.id} with {len(reqs)} requests. Most finish within an hour.")
    return batch.id


def wait(client, batch_id):
    while True:
        batch = client.messages.batches.retrieve(batch_id)
        if batch.processing_status == "ended":
            return
        counts = batch.request_counts
        print(f"  {counts.succeeded} done, {counts.processing} still working ({time.strftime('%H:%M')})")
        time.sleep(60)


def tidy(text):
    """Turns a dash or semicolon the model slipped in into a comma or a full stop."""
    text = re.sub(r"\s*[\u2013\u2014]\s*", ", ", text)
    return text.replace("\uff1b", "\u3002").replace(";", ".")


def collect_results(client, batch_id, plan, files):
    found, failed = {}, []
    for result in client.messages.batches.results(batch_id):
        cid = result.custom_id
        code = cid.rsplit("-", 1)[0]
        if result.result.type != "succeeded" or result.result.message.stop_reason != "end_turn":
            failed.append(cid)
            continue
        text = next((b.text for b in result.result.message.content if b.type == "text"), "")
        try:
            got = {row["id"]: row["text"].strip() for row in json.loads(text)["lines"]}
        except (json.JSONDecodeError, KeyError, TypeError):
            failed.append(cid)
            continue
        for i, english in enumerate(plan[cid]):
            translated = tidy(got.get(i, ""))
            if translated and not FORBIDDEN.search(translated):
                found.setdefault(code, {})[english] = translated
    write(files, found)
    if failed:
        print(f"{len(failed)} requests gave nothing usable ({', '.join(failed[:5])}...). Run again to retry their lines.")


def write(files, found):
    order = [text for _, _, lines in files for text, _, _ in lines]
    shipped = set(order)
    LOCALE.mkdir(parents=True, exist_ok=True)
    for code in LANGUAGES:
        old = load(code)
        merged = {**old, **found.get(code, {})}
        if not merged:
            continue
        kept = {t: merged[t] for t in dict.fromkeys(order) if t in merged}
        (LOCALE / f"{code}.json").write_text(json.dumps(kept, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
        print(f"{code}: {len(kept)} of {len(shipped)} lines translated ({len(kept) - len({k for k in old if k in shipped})} new)")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", choices=["estimate", "run", "collect"])
    parser.add_argument("--languages", default=",".join(LANGUAGES))
    parser.add_argument("--chunk", type=int, default=120)
    parser.add_argument("--model", default="claude-opus-5-6")
    parser.add_argument("--effort", default="medium")
    args = parser.parse_args()
    codes = [c for c in args.languages.split(",") if c]
    unknown = [c for c in codes if c not in LANGUAGES]
    if unknown:
        sys.exit(f"Unknown language: {', '.join(unknown)}. Use {', '.join(LANGUAGES)}.")

    files = read_files()
    if args.command == "estimate":
        estimate(files, codes, args.chunk)
        return

    import anthropic

    client = anthropic.Anthropic()
    if args.command == "collect":
        if not STATE.exists():
            sys.exit("No batch to collect: use run.")
        state = json.loads(STATE.read_text(encoding="utf-8"))
        batch_id, plan = state["batch"], state["plan"]
    else:
        plan, reqs = requests(files, codes, args.chunk, args.model, args.effort)
        if not reqs:
            print("Every line already has a translation.")
            write(files, {})
            return
        batch_id = submit(client, plan, reqs)

    wait(client, batch_id)
    collect_results(client, batch_id, plan, files)
    STATE.unlink(missing_ok=True)


if __name__ == "__main__":
    main()

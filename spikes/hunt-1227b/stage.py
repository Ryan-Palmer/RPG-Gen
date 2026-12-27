# Writes a stage of the second hunt as a scenario set and plays it: python stage.py <stage> <lines.json>. lines.json: {story: {"opening", "setup"?, "from"?: [run, page], "script"}}
import json, os, subprocess, sys, time
stage, lines = sys.argv[1], json.load(open(sys.argv[2], encoding="utf8"))
folder = f"evals/scenarios/hunt-1227b-{stage}"
os.makedirs(folder, exist_ok=True)
for name, story in lines.items():
    out = {k: v for k, v in story.items() if k != "from"}
    if "from" in story:
        run, scenario, seed, page = story["from"]
        out["from"] = {"Run": run, "Scenario": scenario, "Seed": seed, "Page": page}
    json.dump(out, open(f"{folder}/{name}.json", "w", encoding="utf8"), indent=1, ensure_ascii=False)
start = time.time()
code = subprocess.call([os.path.abspath(".run/s-hunt2/RPGGen.Eval.exe"), "run", f"hunt-1227b-{stage}", "--seeds", "1", "--label", f"hunt2-{stage}"], stdout=open(f".run/hunt2-{stage}.log", "w"), stderr=subprocess.STDOUT)
print("exit", code, "minutes", round((time.time() - start) / 60, 2))

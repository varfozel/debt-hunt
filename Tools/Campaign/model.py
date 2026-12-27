"""Whole campaigns on paper: the real numbers of CampaignRules*.cs, the roads of 19 real forests (model/chart.txt), three kinds of players.
Half a minute, no Unity. Says who wins, what is earned by each dawn, why somebody lost, and what it is worth to leave something out.
  python model.py                                     the rules as they are now
  python model.py --set debt=6000,night6=300          the same with other numbers; the names are the fields of class N in model/Model.cs
  python model.py --runs 20                           more campaigns in each forest (10 when left out)
  python model.py --calm                              without the condition that each forest brings along
  python model.py --books                             the book of every day for every kind of player
  python model.py --many settings.txt                 one line of result for each line "name number=value,number=value" ("name -" changes nothing)
Result: on the screen, and model.txt and model.json in <work>/model. What the model cannot see: README.md."""
import subprocess, sys
import paths, rules
a = sys.argv[1:]
if "-h" in a or "--help" in a: sys.exit(__doc__)
many = a[a.index("--many") + 1] if "--many" in a else None
if many: i = a.index("--many"); del a[i:i + 2]
base = [paths.HERE + "/model/chart.txt", paths.fresh(paths.WORK + "/model")]; src = [paths.HERE + "/model/Model.cs"] + rules.rules()
if not many: sys.exit(paths.console("model", src, base + a))
for k, line in enumerate(l.split() for l in open(many, encoding="utf-8-sig") if l.strip() and not l.startswith("#")):
    args = base + a + ["--brief", line[0]] + (["--set", line[1]] if len(line) > 1 and line[1] != "-" else [])
    code = paths.console("model", src, args) if not k else subprocess.run([paths.DOTNET, paths.WORK + "/console/model/t.dll", *args]).returncode
    if code: sys.exit(code)

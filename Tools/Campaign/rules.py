"""The rules of the campaign, the saved game and the code of a friend, tested without the editor and without the game. About half a minute.
  python rules.py               all three
  python rules.py rules         prices, nights, orders, bench: Assets/Scripts/World/CampaignRules*.cs     (tests/RulesTest.cs)
  python rules.py campaign      saved game and debt: WorldRecipe.cs, CampaignState.Debt.cs                (tests/CampaignTest.cs)
  python rules.py online        the code of a friend and the router, with a make-believe router on this PC (tests/OnlineTest.cs)
Exit code 0: every check passed."""
import glob, os, re, sys
import paths
W = paths.PROJECT + "/Assets/Scripts/World/"; T = paths.HERE + "/tests/"; os.environ["TESTS"] = T      # there RulesTest.cs finds forests.txt and near.txt, numbers of real forests
read = lambda p: open(p, encoding="utf-8-sig").read()
rules = lambda: [p.replace("\\", "/") for p in sorted(glob.glob(W + "CampaignRules*.cs"))]

def cut(text, start, end):
    """an enum or a little class out of a file that is full of engine code"""
    i = text.index(start); return re.sub(r"[\r\n]", "", text[i:text.index(end, i) + len(end)])
def campaign():
    state = cut(read(W + "GameManager.cs"), "public enum RunState", "}"); deeds = cut(read(W + "CampaignState.Crew.cs").replace("\r", ""), "public sealed class Deeds", "\n        }")
    out = paths.fresh(paths.WORK + "/console/campaign") + "/"
    # one line for one line, so that the numbers in an error message stay right
    open(out + "Test.cs", "w", encoding="utf-8").write(read(T + "CampaignTest.cs").replace("/*REAL RunState*/", state).replace("/*REAL Deeds*/", deeds))
    return paths.console("campaign", [out + "Test.cs", W + "WorldRecipe.cs", W + "CampaignState.Debt.cs"] + rules(), [out + "saves"])
ALL = dict(rules=lambda: paths.console("rules", [T + "RulesTest.cs"] + rules()), campaign=campaign, online=lambda: paths.console("online", [T + "OnlineTest.cs", W + "CampaignOnline.cs"]))

if __name__ == "__main__":
    want = sys.argv[1:] or list(ALL)
    if any(w not in ALL for w in want): sys.exit(__doc__)
    codes = {}
    for w in want: print("=== " + w, flush=True); codes[w] = ALL[w]()
    print("RESULT " + ", ".join("%s %s" % (w, "passed" if c == 0 else "FAILED") for w, c in codes.items())); sys.exit(any(codes.values()))

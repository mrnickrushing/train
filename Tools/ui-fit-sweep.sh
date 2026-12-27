#!/usr/bin/env bash
# Opens every board at a dozen screen shapes (phones, tablets, foldables) in the running Editor's Play mode and lists
# any text or button that falls outside the screen (Tools/ui-fit-check.csx). Prints one "hud" line per shape and a line
# for every board with something off-screen: no other lines means everything fits.
# Usage: Tools/ui-fit-sweep.sh [out-dir for screenshots]     SHOTS="ipad_4x3:dispatch foldable:hud" picks what to save,
# SIZELIST="name width height" (one per line) replaces the shapes. Needs the Pipeline package (see CLAUDE.md).
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
U=(unity command --project-path "$ROOT")
D="${1:-$ROOT/Library/ui-fit}"; mkdir -p "$D"
CHECK="$(cat "$ROOT/Tools/ui-fit-check.csx")"
SIZELIST="${SIZELIST:-iphone_se_16x9 1472 828
iphone15 1794 828
android_21x9 1800 771
ultrawide 1800 692
android_18x9 1656 828
tablet_5x3 1380 828
tablet_16x10 1324 828
ipad_mini 1260 828
ipad_pro11 1186 828
ipad_4x3 1104 828
foldable 994 828
squareish 904 828}"
unity status --until-ready --project-path "$ROOT" >/dev/null 2>&1 || true
"${U[@]}" editor set_auto_tick --enabled true >/dev/null
"${U[@]}" editor.playmode set_run_in_background >/dev/null
"${U[@]}" script eval --result-only 'var gv=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")); gv.maximized=true; UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1800,830,"iPhone"); return 0;' >/dev/null || true
if ! "${U[@]}" script eval --result-only 'return UnityEngine.Application.isPlaying;' | grep -q '"result": true'; then
  "${U[@]}" editor.playmode start >/dev/null
  e=$((SECONDS + 20)); while [ $SECONDS -lt $e ]; do sleep 1; done
fi
"${U[@]}" console clear >/dev/null
nap() { local e=$((SECONDS + $1)); while [ $SECONDS -lt $e ]; do sleep 0.5; done; }
ev() { "${U[@]}" script eval --result-only "$1" 2>&1 | grep -v "claude-code-hint" | tr -d '\n' | cut -c1-900; echo; }
UI='var u = Ironhorse.Game.UIRoot.Instance; var st = Ironhorse.Game.G.Session.State;'
NOXMAS='var f = typeof(Ironhorse.Game.UIRoot).GetField("_welcomeCard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var w = f.GetValue(u) as UnityEngine.GameObject; if (w != null) UnityEngine.Object.Destroy(w);'
SCREENS=(
 "hud|if (u.WindowOpen) u.CloseWindow();"
 "dispatch|u.OpenTrain(st.trains[0].uid);"
 "fleet|u.OpenFleet();"
 "contracts|u.OpenContracts();"
 "build|u.OpenBuildMenu();"
 "depot_locos|u.OpenDepot(\"locos\");"
 "depot_wagons|u.OpenDepot(\"wagons\");"
 "warehouse|u.OpenWarehouse();"
 "building|u.OpenBuilding(st.buildings[0].uid);"
 "shop|u.OpenShop(null);"
 "shop_nuggets|u.OpenShop(\"nuggets\");"
 "fuel|u.OpenFuel();"
 "pass|u.OpenPass();"
 "foreman|u.OpenForeman();"
 "territory|u.OpenTerritory();"
 "land|u.OpenLand();"
 "timeline|u.OpenTimeline();"
 "daily_payday|u.OpenDaily(\"payday\");"
 "daily_tasks|u.OpenDaily(\"tasks\");"
 "crew|u.OpenCrew(0);"
 "peddler|u.OpenPeddler();"
 "museum|u.OpenMuseum();"
 "garage|u.OpenGarage(null);"
 "christmas|u.OpenChristmas(null);"
 "christmas_advent|u.OpenChristmas(\"advent\");"
 "christmas_market|u.OpenChristmas(\"market\");"
 "story|u.OpenStory(\"overview\");"
 "story_pass|u.OpenStory(\"pass\");"
 "story_shop|u.OpenStory(\"shop\");"
 "story_rank|u.OpenStory(\"rank\");"
 "works|u.OpenWorks();"
 "works_up|u.OpenWorksUpgrades();"
 "repair_shop|u.OpenRepairShop();"
 "vehicle|var ov = typeof(Ironhorse.Game.UIRoot).GetMethod(\"OpenVehicle\", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); ov.Invoke(u, new object[] { System.Enum.ToObject(ov.GetParameters()[0].ParameterType, 0), st.trains[0].uid });"
 "story_site|u.OpenProjectSite(Ironhorse.Game.G.Session.StorySeason.Chapters[0].Def.Id);"
 "site|u.OpenProjectSite(Ironhorse.Core.DepthContent.Projects[0].Id);"
 "ledger|typeof(Ironhorse.Game.UIRoot).GetMethod(\"OpenProgress\", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(u, null);"
 "feats|typeof(Ironhorse.Game.UIRoot).GetMethod(\"OpenFeats\", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(u, null);"
 "settings|typeof(Ironhorse.Game.UIRoot).GetMethod(\"OpenSettings\", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(u, null);"
 "rate_card|u.ShowRateCard();"
)
while read -r name w h; do
  [ -z "$name" ] && continue
  "${U[@]}" script eval --result-only "UnityEditor.PlayModeWindow.SetCustomRenderingResolution($w,$h,\"$name\"); return 0;" >/dev/null
  nap 2
  echo "=== $name ${w}x${h}"
  for s in "${SCREENS[@]}"; do
    id="${s%%|*}"; open="${s#*|}"
    "${U[@]}" script eval --result-only "$UI $NOXMAS $open return 0;" >/dev/null 2>&1
    nap 1
    r="$(ev "$CHECK return res;")"
    case "$r" in *"off-screen 0"*) [ "$id" = hud ] && echo "  $id: $r" ;; *) echo "  $id: $r" ;; esac
    if [ -n "$SHOTS" ] && echo " $SHOTS " | grep -q " $name:$id "; then "${U[@]}" capture game_view --width $w --height $h --output-path "$D/${name}_$id.png" >/dev/null 2>&1; fi
  done
done <<SIZES
$SIZELIST
SIZES
"${U[@]}" console get --result-only | python3 -c "
import sys,json
d=json.JSONDecoder().raw_decode(sys.stdin.read())[0]
c=d.get('groundTruth',{}); print('console errors=%s warnings=%s'%(c.get('consoleErrors'),c.get('consoleWarnings')))
for e in d.get('entries',[]):
  if e.get('level') in ('error','exception','assert'): print(' ',e.get('level'),str(e.get('message',''))[:240])"

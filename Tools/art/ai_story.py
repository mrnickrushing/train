"""Art for the story seasons (Core/Stories.cs): two characters, key art, works interior, emblem, goods icons and the
works building for each season.

  python3 Tools/art/ai_story.py gen [id...]     paid (Higgsfield); skips anything already in art-src/story
  python3 Tools/art/ai_story.py model [id...]   paid: the works_* concepts -> Tripo 3D (review the concept first)
  python3 Tools/art/ai_story.py install         free: into Assets/Resources
"""
import os
import sys
from concurrent.futures import ThreadPoolExecutor

import ai_assets
from ai_assets import BUILDING, ROOT, fetch, hf
from ai_icons import STYLE as ICON
from ai_media import CHAR

SRC = os.path.join(ROOT, "art-src", "story")
UI = os.path.join(ROOT, "Assets", "Resources", "UI")

KEY = ("Wide cinematic key art for a story event in a premium mobile railroad tycoon game: {what} 1880s American frontier, "
       "semi-realistic painted 3D style, rich color, dramatic light, strong depth, crisp detail. No people in the foreground, "
       "no text, no letters, no logos.")
ROOM = ("Interior of {what} Seen from inside at eye level, wide 16:9 view, the machinery large and centred, a clear floor in "
        "front. 1880s American frontier, semi-realistic painted 3D style like a premium mobile tycoon game, warm lamplight, "
        "volumetric light shafts, rich materials, crisp detail. No people, no text, no letters, no logos.")
EMBLEM = ("A single ornate heraldic game event emblem: {what} Semi-realistic painted 3D style like a premium mobile tycoon "
          "game, thick polished metal rim, deep relief, crisp silhouette, soft top-left light, on a fully transparent "
          "background. Nothing else in the frame. No text, no letters, no numbers.")

CHARS = {
    "mags": "Mags Tull, a tough mountain-pass keeper woman in her sixties with a long silver braid, fur-trimmed sheepskin coat, wool scarf, leather gauntlets and tall boots, a lit storm lantern in one hand and snowshoes slung on her back",
    "amos": "Doctor Amos Reed, a kind Black frontier doctor in his forties with a short beard and round spectacles, long charcoal wool overcoat dusted with snow, burgundy scarf, bowler hat, carrying a worn leather medical bag",
    "zora": "Zora Bellamy, a flamboyant exposition director woman in her forties with dark curly hair, scarlet ringmaster tailcoat with gold braid, cream waistcoat, small tilted top hat, riding boots, one arm raised in a showman's welcome",
    "otto": "Otto Lindqvist, a cheerful daredevil balloonist man in his thirties with a blond handlebar moustache, brown leather flying coat, brass goggles pushed up on a leather cap, striped scarf, a coil of rope over his shoulder",
    "ines": "Ines Calderon, a confident river pilot woman in her thirties with dark hair under a navy captain's cap, navy double-breasted pea coat with brass buttons, rolled trousers and rubber boots, a brass telescope in hand",
    "joss": "Joss Harlan, a huge gentle levee boss man in his fifties with a bald head and thick red beard, yellow oilskin coat over suspenders, muddy waders, resting a long-handled shovel on his shoulder",
    "wren": "Professor Wren Adeyemi, a brilliant Black fossil hunter woman in her forties, wide straw field hat, khaki safari jacket with many pockets, long canvas skirt and laced boots, a rock hammer in one hand and a large curved fossil tooth in the other",
    "tobias": "Tobias Quill, a skinny eager newspaperman in his twenties with freckles and ginger hair, green checked suit, press card tucked in the band of a brown derby hat, a pencil behind his ear and an open notebook in hand",
}
KEYS = {
    "whiteout": "a steam locomotive with a glowing headlamp half buried in deep snow drifts in a high mountain pass at blue dusk, a wedge snowplow, rescue lanterns strung along the track, a small railroad town with warm windows in the valley below, driving snow.",
    "expo": "a grand frontier exposition on the prairie at golden evening: red and white striped show tents, a gilded carousel, colourful hot-air balloons rising into the sky, strings of electric lamps, a steam train arriving with bunting on its boiler, fireworks beginning.",
    "highwater": "a swollen brown river in spring flood under storm clouds with one break of golden light, a railroad trestle standing over the rushing water, sandbag levees around a small frontier town, a paddle steamer with its lamps lit, flatcars loaded with bricks.",
    "bonerush": "an enormous half-excavated dinosaur skeleton in the wall of a red desert canyon at sunrise, wooden scaffolds, ropes and canvas dig tents around it, crates on flatcars, a steam locomotive waiting on a spur line, dust glowing in the light.",
}
ROOMS = {
    "whiteout": "a frontier salt and thaw works in winter: a big riveted iron brine boiler with a glowing firebox, a wooden hopper pouring white rock salt, burlap sacks and barrels stacked on a small cart, frosted windows with snow falling outside.",
    "expo": "a joyful exposition workshop in a tall timber hall: a half-inflated red and gold hot-air balloon hanging from the rafters, painted carousel horses on stands, a long cutting table with striped canvas, treadle sewing machines, paint pots.",
    "highwater": "a riverside brick and boat works: a big domed brick kiln glowing orange, racks of red bricks drying, a wooden skiff on trestles being sealed, a water wheel turning beyond an open door with a flooded river outside.",
    "bonerush": "a fossil preparation workshop in a canvas-roofed timber hall: a giant dinosaur skull on a sturdy table under a chain hoist, plaster-wrapped bones, long wooden crates packed with straw, a plaster mixing trough, shafts of dusty sunlight.",
}
EMBLEMS = {
    "whiteout": "a steel-blue shield with a silver snowflake behind a black steam locomotive wedge snowplow seen from the front, crossed brass lanterns below, a few icicles on the rim.",
    "expo": "a scarlet and cream round badge with a gilded carousel horse in front of a striped hot-air balloon, gold laurel and small lamps around the rim.",
    "highwater": "a deep teal shield with a brass ship's wheel over curling river waves and a railroad trestle, red brick lower band, coiled rope around the rim.",
    "bonerush": "a sandstone and bronze round badge with a large tyrannosaur skull in profile over crossed rock hammers, turquoise inlays around the rim.",
}
ICONS = {
    "ev_salt": "a rough wooden bucket heaped with sparkling white and pale pink rock salt crystals",
    "ev_grit": "two plump burlap sacks tied with rope, one open and spilling grey salted road grit",
    "ev_rations": "an open wooden relief crate packed with bread loaves, salted ham, tins and a folded wool blanket",
    "ev_brine": "an oak barrel with iron hoops and a brass tap, frost and small icicles melting off it, pale blue brine dripping",
    "ev_canvas": "a thick rolled bolt of red and white striped canvas tied with cord",
    "ev_tents": "a small round red and white striped show tent with a gold pennant on top",
    "ev_stalls": "a cheerful wooden fair food stall with a striped awning, popcorn, pretzels and a lemonade barrel",
    "ev_balloons": "a red and gold striped hot-air balloon with a wicker basket",
    "ev_clay": "a wooden wheelbarrow heaped with wet reddish-brown river clay",
    "ev_bricks": "a neat stack of red kiln-fired bricks tied with rope",
    "ev_skiffs": "a small wooden rowing skiff with two oars and a coil of rope",
    "ev_crocks": "a large brown glazed stoneware crock of steaming stew with a ladle and a cloth tied at the rim",
    "ev_plaster": "an open canvas sack of fine white plaster powder with a wooden scoop stuck in it",
    "ev_jackets": "a large dinosaur leg bone half wrapped in a white plaster and burlap field jacket",
    "ev_casts": "a white plaster cast of an ammonite fossil on a square plaster slab",
    "ev_fossils": "a long wooden museum crate with its lid ajar, packed with straw, showing a dinosaur skull with big teeth",
    "medallion": "a single thick polished silver-blue enamel medallion coin with a gold winged railroad wheel in relief",
    "renown": "a gold laurel wreath around a bright red five-pointed enamel star badge",
}
WORKS = {
    "whiteout": ("a sturdy frontier thaw works: dark timber and brick two-storey workshop with a steep snow-dusted green tin roof, a tall brick boiler chimney, a raised wooden salt hopper with a chute on one side, stacked barrels and burlap sacks by a wide barn door, a black iron wedge snowplow blade leaning on the wall", "snowy packed earth"),
    "expo": ("a joyful exposition workshop: a tall timber hall painted cream and scarlet with an arched front doorway, red and white striped canvas awnings, gold pennants along the roof ridge, painted carousel horses standing outside and a small red and gold striped hot-air balloon tethered on the roof", "packed earth"),
    "highwater": ("a riverside brick and boat works: a red brick workshop with a rusty tin roof, a big round domed brick kiln with a chimney attached, a wooden water wheel on one side, stacks of red bricks and sandbags, a wooden rowing skiff on trestles in front of an open double door", "muddy earth"),
    "bonerush": ("a fossil hunters' field workshop: a sandstone and timber hall with a cream canvas roof on a timber frame, a complete tyrannosaur skeleton mounted on posts standing beside the entrance, a wooden tripod crane, long museum crates packed with straw, a striped awning", "sandy desert earth"),
}
for _k, (_w, _b) in WORKS.items():
    ai_assets.A["works_" + _k] = dict(cat="Buildings", footprint=15.0, prompt=BUILDING.format(what=_w, base=_b), hero=True)
# What stands at a season's first and last story site once its chapter is finished.
EVENTS = {
    "whiteout": ("a black iron rotary snowplow locomotive with a huge round bladed fan at the front bursting through a tall bank of deep snow on a short piece of railroad track, brass lanterns, icicles on the cab roof", "deep snow", 13.0),
    "expo": ("a grand Victorian carousel: a round red and gold striped canopy with a gold finial and pennants, painted wooden horses on brass poles, a mirrored centre drum, a round wooden platform with steps", "packed earth", 12.0),
    "highwater": ("a river flood defence: a curved levee wall of stacked sandbags and red brick, a tall timber lookout tower with a brass bell and lantern on top, a black iron steam pump with a hose and a wooden rowing skiff tied up", "muddy earth", 13.0),
    "bonerush": ("a complete tyrannosaur skeleton standing upright in a striding pose on a round sandstone plinth, held by a light timber scaffold with rope pulleys, two museum crates and a brass plaque beside it", "sandy desert earth", 12.0),
}
for _k, (_w, _b, _f) in EVENTS.items():
    ai_assets.A["event_" + _k] = dict(cat="Buildings", footprint=_f, prompt=BUILDING.format(what=_w, base=_b), hero=True)
MODELS = [pre + k for k in WORKS for pre in ("works_", "event_")]

JOBS = {}
for k, v in CHARS.items():
    JOBS["char_" + k] = ("2:3", "high", "2k", "transparent", CHAR.format(what=v))
for k, v in KEYS.items():
    JOBS["key_" + k] = ("16:9", "high", "2k", "opaque", KEY.format(what=v))
for k, v in ROOMS.items():
    JOBS["room_" + k] = ("16:9", "high", "2k", "opaque", ROOM.format(what=v))
for k, v in EMBLEMS.items():
    JOBS["emblem_" + k] = ("1:1", "high", "1k", "transparent", EMBLEM.format(what=v))
for k, v in ICONS.items():
    JOBS[k] = ("1:1", "medium", "1k", "transparent", ICON.format(what=v))


def gen(i):
    if i in MODELS:
        return ai_assets.concept(i)
    p = os.path.join(SRC, i + ".png")
    if os.path.exists(p):
        return print("have", p)
    ar, quality, res, bg, prompt = JOBS[i]
    url = hf("generate", "create", "gpt_image_2_5", "--aspect_ratio", ar, "--quality", quality, "--resolution", res,
             "--background", bg, "--prompt", prompt, "--wait")
    fetch(url, p)
    print("art", i, url)


def install():
    from PIL import Image
    for i, job in JOBS.items():
        p = os.path.join(SRC, i + ".png")
        if not os.path.exists(p):
            print("missing", i)
            continue
        im = Image.open(p)
        if job[3] == "opaque":
            im = im.convert("RGB")
            im.thumbnail((1600, 1600))
            im.save(os.path.join(UI, "Story", i + ".jpg"), quality=86)
            continue
        im = im.convert("RGBA")
        im = im.crop(im.getchannel("A").point(lambda a: 255 if a > 12 else 0).getbbox())
        if i.startswith("char_"):
            im.thumbnail((1600, 1600))
            im.save(os.path.join(UI, "Story", i + ".png"), optimize=True)
            continue
        side = max(im.size)
        sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
        size = 512 if i.startswith("emblem_") else 256
        sq.resize((size, size), Image.LANCZOS).save(os.path.join(UI, "Icons", i + ".png"), optimize=True)
    print("installed story season art")


def each(fn, ids, workers):
    def run(i):
        try:
            fn(i)
        except Exception as e:  # keep going; the caller sees which ones failed
            print("FAILED", i, e)
    with ThreadPoolExecutor(workers) as pool:
        list(pool.map(run, ids))


if __name__ == "__main__":
    os.makedirs(SRC, exist_ok=True)
    cmd, ids = sys.argv[1], sys.argv[2:]
    if cmd == "install":
        install()
    elif cmd == "gen":
        each(gen, ids or list(JOBS) + MODELS, 4)
    elif cmd == "model":
        each(ai_assets.model, ids or MODELS, 2)
    elif cmd == "import":
        each(ai_assets.do_import, ids or MODELS, 1)

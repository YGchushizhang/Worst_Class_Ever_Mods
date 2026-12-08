Written by Claude Mythos 5.2
Claude - PBR texture sets (export_v1.07)
========================================
The model was made 2026-11-17 for Garry's Mod RTX Remix. The maps in PBR\ are the same ones the
in-game layer uses, exported as PNG.

This folder:
  Claude.pmx    the model
  textures\     its texture sheets (base colour)
  PBR\          the PBR maps for those sheets
  readme.txt    credits and licence

textures\上衣.png is the 4096 px enhanced jacket sheet (the merged sheet of 2026-11-19, see below);
every other sheet is the original.

Maps in PBR\, named <sheet>_<map>.png:

  _normal     Tangent-space normal map, OpenGL convention (green = +Y up: Blender, Substance).
              For DirectX or Unreal, invert the green channel. Non-colour data.
  _orm        Roughness and metalness packed into one RGB image (the glTF / Unreal "ORM" layout).
              Non-colour data; every channel is linear.
                R  occlusion: plain white. No AO is baked, so leave it unconnected.
                G  roughness: black = mirror, white = fully rough.
                B  metalness: white = metal. Only 上衣, 下装 and 头饰 carry metal; on every other
                   sheet the blue channel is black.
              Blender: Image Texture (Non-Color) -> Separate Color (RGB); G -> Roughness,
              B -> Metallic. Unreal: sRGB off, compression "Masks". glTF: use it as the
              metallicRoughness texture as it is (glTF reads G and B).
  _emissive   Face only: the glow of the eye whites, irises and catchlights. In Blender, use it as
              the Emission colour with a strength of about 0.6 (the in-game fallback level).

There is no separate base-colour map: the sheets in textures\ are the base colour. The maps are
the size the in-game layer uses (4096 px; 下装 3064 px). Several sheets are smaller (face, hair,
身体 and 鞋子 2048 px, 头饰 1024 px), but UVs run 0-1, so the maps line up at any size. In game, the
layer's own base colour is a 4096 px AI upscale of each sheet (上衣 is the enhanced sheet itself,
下装 stays at 3064 px), with the gold texels brightened toward a metal's reflectance, hue kept:
x1.27 on 下装 and x1.35 on 上衣. Those upscales are not in this folder.

What each sheet is set to (roughness; metal only where named):

  face.png    Anime-safe face: skin and mouth 0.60 flat; lashes and brows 0.85; eye white 0.25 with
              a faint glow; iris 0.06 (glassy) with a faint glow; catchlights glow white.
  上衣.png    Cream silk top and black bodice 0.65 (cloth relief); carnelian neckline beads 0.04;
              copper collar bar and gold buttons: satin metal 0.30.
  下装.png    Silk skirt, black and orange panels 0.65. Satin metal 0.30 on the gold rings, beads,
              bars and gold piping, and on the skirt's hem ribbon (one continuous band). Carnelian
              beads and cabochon 0.04; cream silk tassels 0.38.
  头饰.png    The flower hairpin: satin orange petals 0.40; amber centre dome 0.04; gold beads and
              rods in satin metal 0.30; ribbons 0.65.
  前发.png, 后发.png   Hair 0.38.
  鞋子.png    Ivory lace-up leather boots 0.25.
  身体.png    No maps, on purpose: body skin is left exactly as RTX Remix renders it.

These are the values chosen and checked in game for this character on 2026-11-17. Only the jacket
sheet's maps were new then: they were made from the enhanced sheet.

How the jacket maps changed on 2026-11-17, measured on the 76% of the sheet the mesh uses:
  - Relief: the enhanced sheet carries 1.7x the fine detail of the earlier AI upscale, and the
    normal map follows it. Median tilt 3.1 deg (before 1.2); 95th percentile 16.4 deg
    (before 11.5).
  - Roughness: unchanged, mean 0.640.
  - Classes: unchanged. 98.7% cloth, 1.2% gems, 0.1% metal.

The jacket sheet was remade on 2026-11-19, and its maps were redone from it on 2026-11-20:
  - textures\上衣.png is the merged sheet (SHA-256 0706f229d51e5194...): the user's hand fix of
    the streaks on the corset lacing panel and the cape pieces, enhanced again the same way
    (compose\texture_fix\上衣_merged_4k.png; notes in compose\texture_fix\enhance\README.txt).
    It replaced the enhanced sheet of 2026-11-17 (SHA-256 ae2665169868b91f...,
    compose\texture_fix\上衣_enhanced_4k.png): 2.9/255 apart on average, 9.4% of texels more
    than 8/255 apart. The UV layout is the same.
  - PBR\上衣_normal.png and PBR\上衣_orm.png are now made from the merged sheet, with the same
    settings (classes, values, region rules). Measured on the 76% the mesh uses, old -> new:
      normal tilt, median            3.00 -> 2.56 deg
      normal tilt, 95th percentile   16.4 -> 16.1 deg
      roughness, mean                0.640 -> 0.640
      classes                        unchanged: 98.7% cloth, 1.2% gems, 0.1% metal; metal map
                                     identical
    The new normals differ from the old by a median 3.8 deg (95th percentile 15.9) around the
    texels that changed, and by 2.4 deg (95th percentile 8.2) where the sheet did not visibly
    change. Part of the change is therefore the AI stage's own variation: small input changes
    and smaller inference tiles (128, used because the game was running). The two causes were
    not separated.
  - In game the jacket now has its maps again: the merged sheet's live Remix hash is
    0x1F54FF4ECFFFD432 (the old sheet's was 0x99626FBDF2AF7A84).

ChatGPT (OpenAI) API:
  - The enhanced jacket sheet itself was made with it. OpenAI gpt-image-2.6-sunburst produced 16
    tiles at 2x, which were blended onto the repaired sheet with capped detail and seam fades at the
    UV-island borders (compose\texture_fix\enhance\README.txt).
  - The maps in PBR\ are made from that sheet by rpai on the local GPU (PBRify models), so they
    line up with the sheet and its UV islands pixel for pixel.

Changes on 2026-11-20
---------------------
PBR maps merged. Each sheet's _roughness and _metallic maps are now one _orm map (layout above).
The values are copied exactly: G equals the old roughness map and B the old metallic map, byte for
byte, checked on all 7 sheets. 18 files became 15: 7 _normal, 7 _orm, 1 _emissive.

Model centred. Claude.pmx was moved 1.524 MMD units (about 12 cm) forward, along -Z, the way she
faces. Her body is now centred on the origin in the ground plane: the Body mesh's waist and hips
(arms left out) are centred at x 0.000, z 0.000; before, z was +1.524. In Garry's Mod, where Z is
up, this is x, y = 0, 0. Left-right was already centred, and the height is unchanged (soles at 0).
Everything moved by the same amount: 75,474 vertices, 468 bones, 391 rigid bodies and 639 joints.
The move changed nothing else, so motions (VMD), morphs, weights and physics behave as before.
The root bone 全ての親 is now at (0, 0.146, 0.261), still under センター where the author put it.

Side hair loosened. The two front side-hair strands (侧发, rigid bodies and joints cefa_a1-a8 and
cefa_b1-b8) were fully locked: every joint allowed 0 deg of rotation, so each strand moved as one
stiff piece. Their joints now allow a little rotation that widens toward the tip. The root joint
on hair_root stays locked, so the strand stays put at the temple and keeps its drape over the bust:

  joint (a and b alike)   1    2    3    4    5     6     7     8
  front-back and side     0   +-3  +-5  +-7  +-10  +-12  +-15  +-18 deg  (world X and Z)
  twist                   0   +-1  +-2  +-2  +-3   +-3   +-4   +-5  deg  (world Y)

No springs, as on every other joint of the model. Masses, damping, shapes and collisions are
unchanged: the side hair still collides with the body colliders (PMX Editor group 10). Only the
rotation limits of these 16 joints changed (342 bytes).
Measured in Blender 5.2 (mmd_tools, Bullet, 10 substeps): 1 s of settling, then a sideways sway,
a forward-back move and a 60 deg turn. The test is deterministic: two runs of the old model gave
identical numbers. In MMD units, measured relative to the head:
  - Tip movement during motion, RMS: 2.01 / 1.55 (left / right strand; before 0.85 / 0.80).
    Peak: 4.79 / 4.58 (before 2.87 / 2.55).
  - Settling at rest: the tip hangs 1.06 from the authored shape (before 0.45), mostly below
    the bust, where hair hangs free.
  - Clipping: on average 14.3 of the 2,628 side-hair vertices sit inside the jacket or body
    (before 10.8; the authored pose itself has 18), 95th-percentile depth about 0.1 in both.
Not checked in Garry's Mod: Model Hotloader runs its own physics, which may read these limits
differently.

Skirt sheet fixed. textures\下装.png had dark bars painted into six pleat gaps, at the end that
meets the beige rim: two black (the ones visible as dark bars on the hem frill in game) and four
grey. The mesh uses those texels for the hem frill (y about 3) and for the decoration piece at the
waist (裙装饰, y about 9.3). Each bar was replaced with the gap's own clean cross-section, taken
just past the bar and laid along the gap to the rim, so the gap's light shading and its outline
strokes run on unbroken. 8,587 texels changed visibly (by more than 8/255), all inside those six
spots and inside the mesh's UVs; no orange or gold texel and no alpha changed. Sheet positions
(px, 3064 sheet): (2616,709) and (420,2885) black; (1782,774), (491,2053), (967,1123) and
(848,1241) grey. The original sheet is compose\export_v1.07\textures\下装.png (byte-identical
copy) and in Claude.7z. New SHA-256: 2a9fc4df9b7895ff...
PBR\下装_normal.png and PBR\下装_orm.png, and the skirt's in-game maps, were still made from the
sheet before this fix; in-game the fixed sheet shows only after Claude.pmx is imported again.

Jacket maps redone and set up in game. PBR\上衣_normal.png and PBR\上衣_orm.png were made again
from the merged sheet (details above), and the layer for this Claude.pmx was published into the
running game.

The RTX Remix layer
-------------------
For this Claude.pmx (Model Hotloader import e91f3175, 2026-11-20) the layer is
  <GarrysMod>\rtx-remix\mods\ai_pbr\models\anthropic_claude_e91f3175.usda
  (+ textures\anthropic_claude_e91f3175\, 25 DDS)
Its settings, with the reasons for every choice, are in the rpai per-model preset
  %USERPROFILE%\.claude\skills\mmd-remix-pbr\tool\presets\models\anthropic_claude_e91f3175.json
That preset carries over every value of the earlier anthropic_claude_3a515a30.json. One pin
changed: this PMX has a new material, 新規 (index 1: a thin strip across both eyes at brow height,
on face.png), so the skirt's cloth pin moved from index 1 to 2, and 新規 is pinned to face, which
keeps the face sheet's brow rule (0.85) on it.

The layers of the earlier imports (anthropic_claude_3a515a30, anthropic_claude_7cb8ec1c) were
removed on 2026-11-20, so e91f3175 is the only Claude layer and owns every Claude sheet. Their maps
for the shared sheets were the same (byte-identical on 5 sheets; face roughness differed on 0.02%
of texels by at most 0.15). Model Hotloader had already dropped those imports' manifests, so rpai
remove could not resolve them; their .usda files and DDS folders were moved out by hand (mod.usda
rewritten with rpai's writer) to
  %USERPROFILE%\.rpai\removed_layers\2026-11-20_claude\   (+ mod.usda.before)
To bring one back, copy its models\ and textures\ entries back into the mod and run any rpai
publish (it rewrites mod.usda from the models folder).

The layer is keyed to the sheets' Remix texture hashes, not to one import. Re-importing Claude.pmx
with the same sheets keeps every map, so physics or position edits need no new maps. If a sheet
changes (as the jacket did on 2026-11-19), spawn the model, then run rpai hashes, rpai generate
and rpai publish again.

Changes on 2026-11-21
---------------------
Skin tone warmed. The near-white lit skin on textures\face.png and textures\身体.png was pulled down
to the warm ivory of the reference sheets. Measured on an unlit orthographic render of Claude.pmx
(brightest 40% of the visible face skin): #FDF6F4 before, #FAE9E4 after; the 05-cfront reference
sheet measures #FAEAE3 (CIEDE2000 distance to the sheet 4.5 -> 1.2). All visible face skin, median:
#FCF1ED -> #FAE8E2 (sheet #F9E9E2).

How: the painted skin runs along one line in sRGB from the shade tone #EBC7BB to white. Each skin
texel gets a whiteness from 0 (shade tone) to 1 (white), taken from its most pigmented channel.
Texels below 0.30 (about #F1D8CF) are untouched. Above that, the texel moves along
(#F9E9E3 - #FCF5F2) by an amount that grows smoothly with whiteness, so the typical lit tone
#FCF5F2 lands on #F9E9E3 and pure white on #FAEBE6. The gradient stays monotone in every channel,
and no channel was raised anywhere.

What changed:
  face.png   202,635 texels (4.8%), all on the main face island (half face and skull) and its
             edge padding; largest change 20/255.
  身体.png   1,099,889 texels (26.2%) on the seven skin islands (two legs, neck, four hand and
             wrist pieces); largest change 17/255. The two neutral white islands are untouched.
Not changed: shade tones, the blush (#FDD8CC) and its hatch lines, eyes, lashes, brows, lips,
mouth interior, teeth, ear and nape islands, alpha, size (2048 px RGBA) and UVs. The 17 coincident
chin/neck seam vertices sample unchanged texels on both sheets (largest face-to-neck difference
9/255, as before).

SHA-256: face.png 9b83b5e9757e06e3... -> 47214f70e1a183b9...
         身体.png ff20fc052e9fd3f0... -> e455fbd2113859ec...
The originals are in _original_skin_2026-11-21\textures\ (byte-identical copies); copy them back
over textures\ to undo.

Both new files carry an Anthropic Content Credentials (C2PA) chunk (caBX, 5,758 bytes), added
automatically when Claude delivered them. It is ancillary PNG metadata: Pillow, OpenCV and Blender
skip it and decode exactly the computed pixels (checked). Not checked in PMX Editor, MMD or
Garry's Mod.

PBR maps were not regenerated: the UV layout is the same, so PBR\face_orm.png, face_emissive.png
and face_normal.png still line up. The in-game layer was not updated: face.png is a changed
sheet, so it needs the steps in "The RTX Remix layer" above (import Claude.pmx again, spawn the
model, then rpai hashes, rpai generate and rpai publish). 身体.png has no maps.

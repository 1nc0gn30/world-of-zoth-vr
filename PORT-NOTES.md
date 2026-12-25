# World of Zoth — Quest port: shared build contract

Repo: `./` (Unity 6000.6.11f1, URP, Quest 3S, single-pass instanced stereo).
Original game source (read-only reference): `./reference-web-src/src/*.js`
Namespace for ALL scripts: `Zoth`. Script folder: `Assets/Scripts/Zoth/`.

## HARD RULES (violating these breaks the parallel build)
1. Write ONLY the files you own (ownership table below). Do not edit another agent's file.
2. Runtime only: NO `using UnityEditor`, no editor-only APIs, no new packages, no `asmdef`, no scene/asset edits.
3. NO new shaders. Reuse only: `Zoth/Lines`, `Zoth/Dot`, `Zoth/Solid`, `Zoth/Vignette` via `ZothMat`.
4. NEVER run Unity, Unity Hub, or any build (`adb`, Gradle, IL2CPP). The parent does all builds.
   A 100%-CPU OBS livestream + Unity editor are already running — do not start or kill processes.
5. Target Quest 3S at 72 fps: keep per-frame allocations near zero, merge geometry into a few meshes
   via the buffer classes, no `GameObject.Find` in `Update()`, no per-frame `new Mesh()`.
6. Text: the runtime font may fail to resolve on device, so text MUST NEVER render as a bare white
   slab. Any text panel = dark `Zoth/Solid` plate + text on top, and the text colour set explicitly
   from `ZothPal`.
7. Code must compile with no missing symbols. Before you finish, grep your own file for every type
   and member you reference and confirm each one exists (see API inventory). List any symbol you
   reference that you did not define in your return note so the parent can wire it.

## File ownership (one writer per file)

| Owner | Files |
|-------|-------|
| A | `Assets/Scripts/Zoth/ZothRig.cs` (edit), `ZothPlayer.cs` (edit), `ZothBody.cs` (new) |
| B | `ZothWorlds.cs` (new), `ZothZones.cs` (edit), `ZothRuntime.cs` (edit), `Assets/Editor/ZothVerify.cs` (edit) |
| C | `ZothDeckData.cs` (new, pure data) |
| D | `ZothDeck.cs` (new) |

## Frozen integration API (agreed up-front; do not deviate)

```csharp
// A
public class ZothBody : MonoBehaviour {
    public static void Build(ZothRig rig);   // builds arms/hands/torso/legs, adds this component to rig.gameObject
}
// B
public static class ZothWorlds {
    public static List<ZothZone> Build();    // the 17 zones2.js worlds, each with a portal back to "hub"
}
// D
public class ZothDeck : MonoBehaviour {
    public static ZothDeck Mount(Transform parent);  // create deck root + component, return it (do NOT auto-open)
    public void Open(string deckId);                 // open a ZothDeckData deck by id; LogError if missing
    public void Close();
    public bool IsOpen { get; }
}
```
Named objects the parent relies on: the two hand GameObjects are named **`ZothHandL`** and **`ZothHandR`**
(built by `ZothRig.BuildHand`). `ZothRuntime.I.head` is the camera transform (may be null before boot).

## Verified API inventory (confirm exact signatures by reading the file first)

`ZothBuf.cs`
- `class LineBuf`: `void Add(Vector3 a, Vector3 b, Color col)`; `void Add(float ax,float ay,float az,float bx,float by,float bz, Color col)`;
  `void AddFlat(List<float> f, Color col)`; `int Verts`; `Mesh Build(string name)` — Verts counts endpoints (`Verts/2` = segments).
- `class DotBuf`: `void Add(Vector3 p, Color col, float size, float seed)`; `void Add(float x,float y,float z, Color col, float size, float seed)`;
  `int Count`; `Mesh Build(string name)`.
- `class SolidBuf`: `void AddQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)`; `void AddBox(Vector3 ctr, Vector3 size)`;
  `int Verts` (`Verts/4` = quads); `Mesh Build(string name)`.
- `static class ZothMat`: `Shader Lattice|Dot|Solid|Vignette`;
  `Material Lines(string name, Color tint, float intensity, float fogNear, float fogFar, float twinkle)`;
  `Material Dots(string name, float intensity, float fogNear, float fogFar, float twinkle)`;
  `Material Surfaces(string name, Color accent, float fogNear, float fogFar)`.

`ZothPal.cs` — `static class ZothPal`: `BK GD DG DDG BONE COAL ASH RED RED2 RED3 CORE` (Colors);
`struct Theme { string name; Color GD,DG,DDG; }`; `Theme[] Themes`; `int ThemeIndex`;
`Accent` `AccentDim` `AccentDeep`; `string ThemeName(int)`; `Color Hex(string)`; `Color Scale(Color,float)`.
`class ZothRng`: `ZothRng(int seed)`; `float Next()`; `float Range(float a,float b)`.

`ZothGeo.cs`
- `struct ZothCollider`: `static ZothCollider Circle(float x,float z,float r)`; `static ZothCollider Box(float x0,float z0,float x1,float z1)`.
- `class ZothBrush`: holds `LineBuf lines`, `DotBuf dots`, `SolidBuf solid`, `List<ZothCollider> col`, `List<System.Action<float>> anim` (confirm names).
- `static class ZothGeo`: `GroundPlane(ZothBrush, float size, Func<float,float,float> hf, float cell)`;
  `Grid(ZothBrush, float x0,float x1,float z0,float z1, float step, ...)`; `DotPlane(...)`;
  `BoxEdges(LineBuf, float x,float y,float z,float w,float h,float d, Color)`;
  `Building(ZothBrush, float x,float z,float w,float d,float h, ZothRng, ...)`;
  `Ring(List<float>, float cx,float cy,float cz, float r, int n, int dash, char ax)`;
  `Truss(List<float>, float x,float z,float h, float r0,float r1, int levels, int sides)`;
  `Tree(ZothBrush, LineBuf, DotBuf, float x,float y,float z, ZothRng, ...)`;
  `SphereCloud(List<Vector3>, float cx,float cy,float cz, float r, int n, ZothRng)`;
  `Portal(ZothBrush, float x,float z, float rot, Color col)`;
  `Disc(ZothBrush, float cx,float cy,float cz, float r, int n, Color col, float size, float holeR, Vector2 hole)`;
  `StarField(ZothBrush, int n, float radius, Color col)`. **Read lines 41-300 of ZothGeo.cs to get the exact `...` params.**

`ZothZones.cs`
- `class ZothPortal { Vector3 pos; string target; Vector3 spawn; float spawnYaw; string label; float radius=3f; bool locked; }`
  (target `""` = locked). Radius ~3 m triggers the teleport.
- `class ZothZone { string id,name,sub; Vector4 bounds /*x0,z0,x1,z1*/; Vector3 offset,spawn; float spawnYaw;
  Func<float,float,float> h; List<ZothCollider> col; List<ZothPortal> portals; List<Action<float>> anim;
  GameObject root; Color rainCol; float stars; float ambBase;
  Vector3 WorldSpawn; Vector3 ToWorld(Vector3); Vector3 ToLocal(Vector3); }`
- `static class ZothZones`: `const float Spacing = 900f;` `List<ZothZone> Build()`;
  internals you should copy the pattern of: `ZothZone NewZone(ZothBrush b, string id,string name,string sub, Vector3 offset, float ambBase)`,
  `void Mount(ZothZone z, ZothBrush b, Color accent, float fogNear, float fogFar, float lineTwinkle)`,
  `GameObject AddMesh(...)`, `GameObject Piece(...)`. Hub is built at offset `(0,0,0)`, forest `(Spacing,0,0)`, relay `(-Spacing,0,0)`.
  The hub already declares 4 gates, two live (`forest` at -50,0,0 / `relay` at 50,0,0) and two placeholders
  (`fiber tunnels · locked`, `collapse streets · locked`); forest/relay each have one locked placeholder
  (`physarum caves · locked`, `mode-7 skyline · locked`).

`ZothRuntime.cs` — `class ZothRuntime`: `Dictionary<string,ZothZone> zones`; `ZothZone current`;
`Transform head`; `Transform rig`; `void BuildWorld()` (calls `ZothZones.Build()`, fills `zones`);
`void RebuildWorld(Vector3 keepLocal, float keepYaw, string keepZone, int theme)`;
`void SetZone(ZothZone z, Vector3 localPos, float yawDeg, bool flash)`; `AudioClip Sfx(string name)`.

`ZothRig.cs` — `class ZothRig`: `public static ZothRig I;` `static Font Font_`; `TextMesh hudT,titleT`;
`TextMesh Text(Transform parent, string name, float width, TextAnchor anchor, int size, Color col)`;
`static void Fit(TextMesh tm, float width)`; `static void Billboard(Transform t, Vector3 from, float width)`;
`void BuildHand(ref Transform hand, string name)`; `void BuildHud()`; `void BuildTitle()`;
`void BuildGateLabels(ZothZone z)`; `void BuildBeam()`; per-frame `if (hudT != null) Billboard(hudT.transform, rt.head.position, 0.15f);`

`ZothPlayer.cs` — `class ZothPlayer`: `public static ZothPlayer I;` `Material vigMat, flashMat; float flash;`
`public void TriggerFlash() { flash = 0.85f; }`; `void BuildVignette(Transform head)` (vignette quad parented to head,
`Zoth/Vignette`, `_InnerRadius 0.44`, `_OuterRadius 1.06`); in `Update()`:
`flash -= dt*1.5; float amt = Mathf.Max(want*0.7f, flash);` then lerps `_Amount` and **lerps `_Color` from black toward bright `ZothPal.Accent`** = the white pop.

## The 20 worlds (id | name | subtitle/technique)
Core (`ZothZones.cs`): `hub | the relit city | hub`; `forest | rest woods | EP10`; `relay | the hollow | EP10`.
New (`zones2.js`, owner B, offset spacing 2..18 × `Spacing`):
`fiber | fiber tunnels | hilbert curve · kraken` ; `clock | sand clocktower | falling sand · 06:12` ;
`streets | collapse streets | wave function collapse · athena` ; `foundry | doom-fire foundry | ignis` ;
`caves | physarum caves | the slime trail · lycan` ; `mirrors | hall of mirrors | every clone has a seam` ;
`deep | deep-water memory | leviathan remembers` ; `skyline | mode-7 skyline | 21 skybeams · the source` ;
`abyss | sub-lattice abyss | menger trench · depth 4096m` ; `citadel | zero-knowledge citadel | pantheon sanctum · archon-0` ;
`nullcore | the null core | memory singularity · 06:13` ; `loom | the quantum loom | entangled spindle · 06:14` ;
`vault | the chrono-vault | celestial orrery · 06:15` ; `astral | the astral relay | stellar astrolabe · 06:16` ;
`omega | the omega foundry | reactor crucible · 06:17` ; `horizon | the dawn horizon | solar archway · 06:18` ;
`rooftop | the rooftop | 06:12`.
Original playable content: 6 acts (`act1`..`act6`), 20 labs (`lab_prompt`, `lab_halluc`, `lab_inject`, `lab_jail`,
`lab_leak`, `lab_agent`, `lab_fake`, `lab_ctf`, `lab_rag`, `lab_supply`, `lab_timing`, `lab_collude`, `lab_attest`,
`lab_zkp`, `lab_sandbox`, `lab_master`, `lab_history`, `lab_nous`, `lab_hermes`, `lab_zoth_sovereign`), 4 ops, bosses.

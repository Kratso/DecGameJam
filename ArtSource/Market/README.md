# El Mercado · Source art

[Scene handoff and matched cameras](../../docs/features/mvp-g-market.md) ·
[Unity assets](../../Assets/HumanosVsPalomas/Market) · [Paving detail](../../docs/features/mercado/sol/paving.jpg)

## Edit the library

Open [Mercado.blend](Mercado.blend) with Blender 5.1.1. It contains the
assembled high-detail meshes, their materials and a scale display.
[Plaza.blend](Plaza.blend) places those meshes as linked instances in
the same positions as the Unity scene. [Puesto.blend](Puesto.blend) previews
one bay with independent stock and cloth colours on both sides. Keep all
three files together in the repository folder layout. The images use relative
paths under `Assets/HumanosVsPalomas/Market/Textures`. No scripts need to run.

- Edit the mesh in the library, then reload the linked library in Plaza.
  A change in Edit Mode propagates to users of that mesh. Make a single
  user only when the design genuinely needs a different mesh. Moving a
  display object in the library does not move the game placement.
- One metre per unit. Blender X, Y, Z correspond to Unity X, Z, Y.
  Five cameras are in the first collection. Frame 1 reproduces the
  authored layout. Frames 2–211 play one 7 s exchange at 30 Hz.
  The warning starts on frame 17, the cover change is at 167.
  The timeline is for review. Unity owns placement, LODs, gameplay,
  collision and interaction anchors.
- P00 is the common stall. C is the counter, L the gates, M the crank,
  R the roller, T the fabric and V the valance. Each bay can have a
  different stripe and goods on either side. Use the scene's
  **Humanos vs Palomas → Edit market stall** tool in Unity.
- The street pitch is 10 m. E00 supplies the common shell, I and D
  close exposed ends, J joins corners and E06I/E06D face the streets.
  Do not put end walls between adjacent modules. E01, M02 and J02
  retain the approved pilot meshes and their own baked surfaces.

## Preview a stall

Open [Puesto.blend](Puesto.blend) in Blender 5.1.1. The selected P00
object has a Geometry Nodes modifier. Its four menus are in the wrench
tab. **Frente** and **Toldo sur** control the side facing the camera.
**Reverso** and **Toldo norte** control the opposite side. Leave camera
view with Numpad 0 and orbit to see the back. The default pairs a
flower display on rose with a bakery on saffron.

- P00 leaves the counter empty. P01–P06 select a trade. P04 removes
  the counter for the clothes rail. **Manivela** previews the single
  crank at the end of a group.
- Duplicate P00 with Shift+D to compare arrangements. Both objects use
  the same mesh library and texture atlas. The seven colours change the
  stripe tint. The two faces give 49 × 49 combinations.
- Use the Unity stall editor to apply the choice in the scene. The
  [layout rules](../../docs/features/mvp-g-market.md#change-the-stall-once)
  protect the kiosk and rail locations. The preview stays outside Assets.

## Runtime import

Each of the 82 modules has one FBX with mesh suffixes `_D0`, `_D1`
and `_D2`. These are the near, middle and far representations. The
prefabs use per-piece screen-size thresholds and keep small decorations
independent from the host structure. Simple identical parts can keep
one renderer. The Paving file contains four flat submeshes in four
objects, 1,278 triangles total including the streets. It has no individual
stone meshes. The playing surface keeps the original fixed floor collider.

Use FBX at unit scale 1, metre units, −Z forward and Y up. Apply axis
conversion at export. Preserve the pivot, mesh names, UV0 and vertex colours.
On reimport keep file scale, imported normals, MikkTSpace tangents,
optimized meshes and read/write off. No material import, cameras, lights,
animation or rig. Update the existing file in place, keeping its .meta.
Re-export all three levels after a shape change. A high mesh alone will
not update the near/far transitions or their baked details.

| Data | Import and shader meaning |
| --- | --- |
| Colour | sRGB. BC7 on Windows. The common brush atlas is 4096². The sky wraps horizontally. |
| Normal | Tangent +Y, normal map import, BC5 on Windows. |
| Props RM | Linear RGB for roughness, metal and leaf response. The pilots have separate surface maps per level. |
| Vertex tint | Linear RGB8 encodes the square root of the linear multiplier divided by six. Alpha selects the stripe at .98 or above, otherwise controls the emission contribution. |
| Ground Surface | Linear RGB for height, occlusion and smoothness. Ground textures repeat, use mipmaps and are 2048² in Unity. |

The opaque material decodes the atlas and vertex tints before shading.
The cloth and enamel finishes reuse the same maps. Glass has its own
transparent pass. Keep the floor keyword on all four ground materials.
The built-in renderer uses instancing on shared painted surfaces.

## Rebuild a ground material

The four high-poly tile sources are supplied as Blender recipes plus
the five original pigment images. They create editable scenes outside
the Unity asset tree. No Blender add-on, pip install or npm install is needed.
Use Python 3, Blender 5.1.1 and Node 20 or later from the checkout root.

```text
python ArtSource/Market/Ground/material.py A1
python ArtSource/Market/Ground/material.py A1 --bake
```

Pass `--blender` or `--node` with an executable path when needed.
The first command creates `Builds/MarketGround/A1.blend`. Edit the
originals in the first collection. Repeated neighbours are linked.
The second command bakes the saved scene. Use `--out` for a new working
directory and `--bake --proof` for a 512 px test with separate preview
output. The default 4096 px pass needs several minutes and free working
space for floating point samples. Keep one bake active per tile.

| Tile | Material | Repeat | Height range |
| --- | --- | --- | --- |
| A1 | Lonja clara, shell limestone | 2.40 m | 0–5 mm |
| B1 | Espiga de horno, herringbone brick | 1.80 m | 0–5 mm |
| C1 | Ola de puerto, wave mosaic | 2.40 m | 0–6 mm |
| D1 | Verde de sombra, grass | 2.00 m | 0–12 mm |

Cycles projects a periodic 3 × 3 neighbourhood at four subpixel offsets.
The encoder builds a horizon occlusion estimate, averages colour in linear
space and renormalizes tangent normals. Height and inverse depth retain
16 bits each. Inspect `Maps/4K` and `Maps/2K`, including all four edges.
Copy only the approved `Textures/*_Color.png`, `*_Normal.png` and
`*_Surface.png` to the corresponding existing paths. A clean rebuild
of all four sources reproduced the twelve checked-in ground images
byte for byte on the authoring machine.

## Credits and boundaries

Original environment, geometry, material setup and placement for
**Humanos vs Palomas** by David1705 with Codex, based on the team's
Sol de azulejo art direction and the approved market studies. Painted
pigments, print artwork and sky were made for this project with OpenAI
image generation. Meshes, UVs and relief were authored in Blender and
the ground was baked with Cycles. No external model pack or photography
is required. The existing wooden cast, clips, original models and gameplay
remain the work of the project team. Review images and the silent motion
clip show this project in Unity.

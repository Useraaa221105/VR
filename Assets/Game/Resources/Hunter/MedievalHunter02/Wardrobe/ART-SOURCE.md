# Hunter 02 detailed character visual provenance

## Wardrobe
Grab3D, Medieval Villager (rigged GLB), https://grab3d.com/models/characters/medieval-villager/
Download: https://grab3d.com/dl/medieval-villager-rigged/medieval-villager-rigged.glb
License: CC0 1.0, see LICENSE.txt. Source SHA256: C7E547BDF9DA3E770F8B89B25EF78FF241601678F08BA487CE374F02AAC57C2D
The upstream asset is AI-assisted (Meshy source cleaned and verified in Blender), as disclosed by the author. Rigged source comprised 300,000 triangles; optimized with meshoptimizer 1.2.0 using retained position, UV and normal attributes, then divided into four visual regions and fitted to the existing avatar's 24 source-to-game bone map. Donor gloves/hands and face are excluded. Existing physical equipment interaction mounts, inventory backpack and calibrated finger tracking remain unchanged.
Color grading, buckle and boot fitting, character rig binding, URP conversion and pose control are this project's adaptations. GLB roughness green channel was inverted into URP smoothness alpha; source normals are retained.

## Head
Grab3D, Teenager (rigged GLB), https://grab3d.com/models/characters/teen-character/
Download: https://grab3d.com/dl/teen-character-rigged/teen-character-rigged.glb
License: CC0 1.0, see Head-LICENSE.txt. Source SHA256: 8609B3751BA6A9FB222A9832C1B94A0810EB20FBFAA26345E65FAAEB3CB2032E
Only the coherent head, eyes, ears, partial neck and hair are used, not the source modern clothing. Head geometry was optimized, fitted, recolored and subtly reshaped. This head is attached to the existing VR pose anchor, not controlled by an imported animation.

## Articulated anatomical gloves
MakeHuman Community hm08 (CC0), original anatomical hand topology and original soft metacarpal/finger weights. Source docs/license: https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/LICENSE.md .
Pinned weights: https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/rigs/default_weights.mhw ; SHA256 0F3641D651AE3D00AD6B4CCEE43142EDB109D3BD909D27D9E4139EF1BEED8625 .
Pinned joint metadata: https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/rigs/default.mhskel ; SHA256 99F179BCE0AA850B45D4191A1D0D234C5851F881C057439470DED3BDDF729A24 .
Per-hand render mesh: 1,689 vertices / 3,339 triangles. Rest-shape transfer to existing wrist/finger dimensions and custom glove albedo/normal are authored adaptations. Distal thumb weights merge into the existing second thumb bone; controller transforms, grip poses and hit geometry remain untouched.

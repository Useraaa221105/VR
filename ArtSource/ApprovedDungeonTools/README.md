### Final metal atlas and shield bowl UV

generate_approved_tools.py is the base construction recipe. To reproduce the final metal atlas and planar shield UV, run python ArtSource/ApprovedDungeonTools/apply_planar_uv_recipe.py (Python with NumPy and Pillow).
This companion recipe reads the repository art only and writes candidates under the system temporary directory PodzApprovedTools/PlanarUV_reproduced.
It checks ordered OBJ positions and face topology against the existing shield and preserves all nonmetal atlas pixels from the current assets. Compare the output manifest before copying the four outputs into the game.
The historical planar recipe can reject a later compact shield when its ordered vertex positions differ. Keep that safety check enabled; do not copy staged results until the mesh recipe and the active shield have been reconciled.
The base generator stages candidate assets in the system temporary directory PodzApprovedTools/BaseKit_reproduced; it does not overwrite Unity Assets. Do not copy the base output over active Unity assets without comparing the approved planar UV and metal finish from the companion recipe.

Compact T01/T05 and T02 geometry: run compact_t01_t05.py and compact_t02_net.py to stage OBJ, derived icons and size stats in the temp directory. They do not write into Assets.

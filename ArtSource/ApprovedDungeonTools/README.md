### Final metal atlas and shield bowl UV

generate_approved_tools.py is the base construction recipe. To reproduce the final metal atlas and planar shield UV, run python ArtSource/ApprovedDungeonTools/apply_planar_uv_recipe.py (Python with NumPy and Pillow).
This companion recipe reads the repository art only and writes candidates under the system temporary directory PodzApprovedTools/PlanarUV_reproduced.
It checks ordered OBJ positions and face topology against the existing shield and preserves all nonmetal atlas pixels from the current assets. Compare the output manifest before copying the four outputs into the game.
Do not apply the base generator by itself over active Unity assets; the approved planar UV and metal finish come from this second recipe.

Compact T01/T05 and T02 geometry: run compact_t01_t05.py and compact_t02_net.py to stage OBJ, derived icons and size stats in the temp directory. They do not write into Assets.

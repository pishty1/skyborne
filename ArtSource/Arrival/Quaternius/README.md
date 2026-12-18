# Alder Cutoff model sources

All sixteen GLBs are by Quaternius, released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

* [Ultimate Nature](https://quaternius.com/packs/ultimatenature.html) via the [showcase GLB conversion](https://github.com/trebeljahr/quaternius-showcase/tree/e47a86cdc6a7c57ea8c8e515602953da2e24c50e/public/glb/nature_pack). The twelve vegetation and rock files retain their source names.
* [Modular Train](https://quaternius.com/packs/modulartrain.html) via Poly Pizza. [Engine](https://poly.pizza/m/WY84FHug9s), [Coach](https://poly.pizza/m/woQPFlzPHM), [Wagon](https://poly.pizza/m/JCwr52pnuO) and [Rail](https://poly.pizza/m/huCpr8nhu0) correspond to the local filenames.

From the project root, run `blender --background --factory-startup --python Tools/Arrival/upper_line.py` with Blender 3.4.1 to regenerate the three FBX files in Assets/Resources/Arrival. The script simplifies the foliage, bakes the colours, groups the roadside by distance and keeps the wheelsets separate for animation. Match the road curve and café clearance in ArrivalDrive when changing the route.

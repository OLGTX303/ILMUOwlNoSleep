# NVIDIA SimReady assets

From [nvidia/simready-assets](https://huggingface.co/datasets/nvidia/simready-assets)
(revision 653d91e182011f357cf1644013cc94ddf194d349), found through
[SimReady Central](https://huggingface.co/spaces/nvidia/simready-central).

© NVIDIA Corporation. Licensed under Creative Commons Attribution 4.0 International (CC-BY-4.0);
each folder keeps its `LICENSE.txt`.

**Changes made:**
- Converted from OpenUSD with `unity-twin/Tools/usd2unity.py` to a gzip mesh for Unity (metres, Y up).
- Textures are downscaled to 512 px and the albedo is saved as JPG.
- ORM maps are repacked into URP's metallic/occlusion/smoothness layout.

| Folder | Used as |
|---|---|
| box_cardboard_b02 | parcels on the belt and pallet |
| conveyor_belt_a05 | roller conveyor modules |
| pallet_block_a07 | pallet |
| rack_f04 | steel shelf |
| rack_long_empty_a01 | warehouse pallet rack |
| chair_office_amf_black_a01 | office chair |
| bin_waste_a04 | waste bin |

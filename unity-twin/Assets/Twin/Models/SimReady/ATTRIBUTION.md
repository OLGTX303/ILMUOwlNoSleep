# NVIDIA SimReady assets

From [nvidia/simready-assets](https://huggingface.co/datasets/nvidia/simready-assets)
(revisions 653d91e182011f357cf1644013cc94ddf194d349, 21b045a878e13d4ca922f0f8ebc2ff1e84bb06d4 and 19512d4), found through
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
| container_gray_c04 | storage totes on the racks |
| crate_blue_a01 | crates on the racks and the AGV load |
| computer_monitor_office_a01 | office monitor |
| appliance_refrigerator_twoDoor_a01 | kitchen fridge |
| fixture_cabinet_single_a01 | kitchen base cabinets |
| kitchenware_kettle_r01 | kettle |
| appliance_toaster_a01 | toaster |
| kitchenware_cup_d01 | cups |
| sanitary_sink_wallMounted_a01 | bathroom sink |
| furniture_couch_a01 | living-room sofa |
| furniture_table_coffee_low_a01 | living-room coffee table |
| decor_plant_dried_vase_a01 | plants |
| decor_painting_a01 | living-room painting |

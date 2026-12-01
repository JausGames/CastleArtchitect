# SiegeLookData.json schema

Read at runtime by `CastleArchitect.Siege.SiegeLookSettings.Parse` (Story 010, Brief MVP feature 10). Keys are snake_case.
Colours are not here: they are the art-bible palette in `CastleVisualStyle.Palette`. Walker height is `2 * walker.body_scale`
in `WaveData.json` (0.081 gives 0.162 units, 0.45 of a one-block wall of 0.36 units; art bible 3.3 asks 0.35 to 0.5).
"Cell edge" sizes are fractions of the cell's shortest edge; "blocks" are one block height (0.36 units).

## walker

| Key | Unit | Meaning |
|---|---|---|
| `lean_degrees` | degrees | Forward lean (art bible: 10 to 15). |
| `spike_height_fraction` | fraction of walker height | Height of the spike helmet. |
| `body_width_ratio` | fraction of walker height | Body width. |
| `spike_base_ratio` | fraction of body width | Helmet base diameter. |
| `waddle_roll_degrees` | degrees | Peak roll while walking (art bible: about 8). |
| `waddle_steps_per_second` | 1 / second | The roll swings to the other side every step. |
| `hit_duration` | seconds | Squash-and-recoil when hit. |
| `hit_squash` | fraction | Peak height lost when hit. |
| `hit_recoil` | world units | Peak backward shove when hit. |
| `fall_duration` | seconds | Time to tip over when defeated. |
| `fallen_clear_delay` | seconds | How long a defeated walker stays after Review begins. 0 clears it as Review begins. |

## shot

| Key | Unit | Meaning |
|---|---|---|
| `trail_time` | seconds | Length of the motion trail. |
| `trail_width_ratio` | multiple of shot diameter | Trail width at the shot; it tapers to nothing. |

## damage

| Key | Unit | Meaning |
|---|---|---|
| `patch_centre`, `patch_depth`, `patch_width` | cell edge | Placement and size of a Kiln Core patch on a face. |
| `chip_patch_height`, `chip_patch_lift` | blocks | Chip patch height and centre height. |
| `crack_patch_height`, `crack_patch_lift` | blocks | Crack patch height and centre height. |
| `scar_size` | cell edge | Breach scar on the ground. |
| `scar_thickness` | blocks | Breach scar thickness. |
| `rim_border` | cell edge | Width of the Test-only `#E8622C` rim around each crack patch. |
| `rim_depth_fraction` | fraction of patch depth | Keep below 1 so the patch stays in front of its rim. |
| `rim_emission_intensity` | HDR multiplier | Rim glow. Kept low so bloom does not wash `#E8622C` toward Ember Gold. |
| `chip_chunk_count`, `crack_chunk_count` | chunks | Kiln Core chunks spilled at the foot of the attacked face. |
| `chunk_size` | cell edge | Spilled chunk size. |
| `chunk_reach` | cell edge | How far spilled chunks reach past the face. |
| `crack_shard_count` | shards | Shards that break the top outline of a crack. |
| `shard_tilt_degrees` | degrees | Outward tilt of a shard. |
| `shard_height` | blocks | Shard height. |
| `shard_width`, `shard_spacing` | cell edge | Shard width and gap. |
| `inner_rubble_chunks` | chunks | Rubble heaped on a breach. |
| `apron_chunks` | chunks | Rubble in the apron on the side the attack came from. |
| `apron_length` | cell edge | Apron reach past the cell edge. |
| `apron_spread_degrees` | degrees | Half-angle of the apron fan. |
| `scorch_radius` | cell edge | Scorch mark radius at a tower that fired. |
| `scorch_offset` | cell edge | Push of the scorch toward the target fired at. |
| `scorch_thickness` | world units | Scorch thickness. |
| `scorch_width_ratio` | fraction of scorch length | Width of the burn streak across the firing line; the streak is turned toward the target. |

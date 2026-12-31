<p align="center">
  <img src="assets/logo/Yotsuba_Shader_logo.png" alt="Yotsuba Shader" width="100%">
</p>

# YotsubaShader

**Write shaders in C# and compile them to the backend you need.**

[Website](https://yotsubashader.com) · [Documentation](https://learn.yotsubashader.com) · [Playground](https://yotsubashader.com/playground/) · [Releases](https://github.com/KMemphis/YotsubaShader/releases)

## Compiles to

| API / Engine | Format |
| --- | --- |
| Vulkan | SPIR-V (`.spv`) |
| DirectX | HLSL (`.hlsl`) |
| OpenGL | GLSL (`.glsl`) |
| OpenGL ES, WebGL | GLSL ES (`.gles`) |
| Metal | MSL (`.msl`) |
| WebGPU | WGSL (`.wgsl`) |
| CUDA | CUDA C++ (`.cu`) |
| CPU | C++ (`.cpp`) |
| MonoGame | MonoGame effect (`.mgfx`) |
| KNI | KNI effect (`.knifx`) |
| FNA | FNA effect (`.fxb`) |
| Godot | Godot Shading Language (`.gdshader`) |
| Unity | ShaderLab (`.shader`), compute shader (`.compute`) |

CUDA and the engine formats are plugins, installed the first time you use them.

Vertex, fragment and compute stages. Write in the vocabulary you already know (HLSL, GLSL, Metal, Vulkan or WGSL style); the output target is chosen separately when you compile.

## Made with YotsubaShader

<p align="center">
  <a href="https://learn.yotsubashader.com/en/examples/geode-ancient/"><img src="assets/shaders/geode-ancient.webp" alt="Geode Ancient, with the model before the shader in the corner" width="32%"></a>
  <a href="https://learn.yotsubashader.com/en/examples/dawn-valkyrie/"><img src="assets/shaders/dawn-valkyrie.webp" alt="Dawn Valkyrie, with the model before the shader in the corner" width="32%"></a>
  <a href="https://learn.yotsubashader.com/en/examples/cosmic-sphere/"><img src="assets/shaders/cosmic-sphere.webp" alt="Cosmic Sphere, with the model before the shader in the corner" width="32%"></a>
</p>
<p align="center">
  <a href="https://learn.yotsubashader.com/en/examples/abyssal-kraken/"><img src="assets/shaders/abyssal-kraken.webp" alt="Abyssal Kraken, with the model before the shader in the corner" width="32%"></a>
  <a href="https://learn.yotsubashader.com/en/examples/kintsugi-tiger/"><img src="assets/shaders/kintsugi-tiger.webp" alt="Kintsugi Tiger, with the model before the shader in the corner" width="32%"></a>
</p>

<p align="center"><sub>In the corner of each image, the same model without the shader. Click an image to build that shader step by step.</sub></p>

<details>
<summary><b>See 95 more shaders, each with its tutorial</b></summary>

### Creatures

<table>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/abyssal-octopus/"><img src="assets/shaders/abyssal-octopus.webp" alt="" width="150"><br><sub>Abyssal Octopus</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ashen-colossus/"><img src="assets/shaders/ashen-colossus.webp" alt="" width="150"><br><sub>Ashen Colossus</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/aurora-fox/"><img src="assets/shaders/aurora-fox.webp" alt="" width="150"><br><sub>Aurora Fox</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/blossom-fox/"><img src="assets/shaders/blossom-fox.webp" alt="" width="150"><br><sub>Blossom Fox</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/corrosive-beast/"><img src="assets/shaders/corrosive-beast.webp" alt="" width="150"><br><sub>Corrosive Beast</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/crimson-beast/"><img src="assets/shaders/crimson-beast.webp" alt="" width="150"><br><sub>Crimson Beast</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/crimson-nanoswarm/"><img src="assets/shaders/crimson-nanoswarm.webp" alt="" width="150"><br><sub>Crimson Nanoswarm</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/cursed-tree/"><img src="assets/shaders/cursed-tree.webp" alt="" width="150"><br><sub>Cursed Tree</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/eclipse-tiger/"><img src="assets/shaders/eclipse-tiger.webp" alt="" width="150"><br><sub>Eclipse Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/event-horizon/"><img src="assets/shaders/event-horizon.webp" alt="" width="150"><br><sub>Event Horizon</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/foxfire-spirit/"><img src="assets/shaders/foxfire-spirit.webp" alt="" width="150"><br><sub>Foxfire Spirit</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/galaxy-fox/"><img src="assets/shaders/galaxy-fox.webp" alt="" width="150"><br><sub>Galaxy Fox</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ink-tiger/"><img src="assets/shaders/ink-tiger.webp" alt="" width="150"><br><sub>Ink Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/lava-tiger/"><img src="assets/shaders/lava-tiger.webp" alt="" width="150"><br><sub>Lava Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/magma-nautilus/"><img src="assets/shaders/magma-nautilus.webp" alt="" width="150"><br><sub>Magma Nautilus</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/mercury-beast/"><img src="assets/shaders/mercury-beast.webp" alt="" width="150"><br><sub>Mercury Beast</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/nebula-tiger/"><img src="assets/shaders/nebula-tiger.webp" alt="" width="150"><br><sub>Nebula Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/opal-leviathan/"><img src="assets/shaders/opal-leviathan.webp" alt="" width="150"><br><sub>Opal Leviathan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/permafrost-tiger/"><img src="assets/shaders/permafrost-tiger.webp" alt="" width="150"><br><sub>Permafrost Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/prism-tiger/"><img src="assets/shaders/prism-tiger.webp" alt="" width="150"><br><sub>Prism Tiger</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/rift-shade/"><img src="assets/shaders/rift-shade.webp" alt="" width="150"><br><sub>Rift Shade</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/silver-moonwolf/"><img src="assets/shaders/silver-moonwolf.webp" alt="" width="150"><br><sub>Silver Moonwolf</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/solar-fenrir/"><img src="assets/shaders/solar-fenrir.webp" alt="" width="150"><br><sub>Solar Fenrir</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/spectral-tiger/"><img src="assets/shaders/spectral-tiger.webp" alt="" width="150"><br><sub>Spectral Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/storm-wolf/"><img src="assets/shaders/storm-wolf.webp" alt="" width="150"><br><sub>Storm Wolf</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/tempest-beast/"><img src="assets/shaders/tempest-beast.webp" alt="" width="150"><br><sub>Tempest Beast</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/tesla-kraken/"><img src="assets/shaders/tesla-kraken.webp" alt="" width="150"><br><sub>Tesla Kraken</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/threadweave-tiger/"><img src="assets/shaders/threadweave-tiger.webp" alt="" width="150"><br><sub>Threadweave Tiger</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/totem-spirit/"><img src="assets/shaders/totem-spirit.webp" alt="" width="150"><br><sub>Totem Spirit</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/umbral-wolf/"><img src="assets/shaders/umbral-wolf.webp" alt="" width="150"><br><sub>Umbral Wolf</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/witchwood-horror/"><img src="assets/shaders/witchwood-horror.webp" alt="" width="150"><br><sub>Witchwood Horror</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/worldtree-guardian/"><img src="assets/shaders/worldtree-guardian.webp" alt="" width="150"><br><sub>Worldtree Guardian</sub></a></td>
</tr>
</table>

### Characters

<table>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/blue-hologram/"><img src="assets/shaders/blue-hologram.webp" alt="" width="150"><br><sub>Blue Hologram</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/comic-heroine/"><img src="assets/shaders/comic-heroine.webp" alt="" width="150"><br><sub>Comic Heroine</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/crimson-lotus/"><img src="assets/shaders/crimson-lotus.webp" alt="" width="150"><br><sub>Crimson Lotus</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/cyber-circuit/"><img src="assets/shaders/cyber-circuit.webp" alt="" width="150"><br><sub>Cyber Circuit</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ember-berserker/"><img src="assets/shaders/ember-berserker.webp" alt="" width="150"><br><sub>Ember Berserker</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/forge-fury/"><img src="assets/shaders/forge-fury.webp" alt="" width="150"><br><sub>Forge Fury</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ghost-camo/"><img src="assets/shaders/ghost-camo.webp" alt="" width="150"><br><sub>Ghost Camo</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/gilded-idol/"><img src="assets/shaders/gilded-idol.webp" alt="" width="150"><br><sub>Gilded Idol</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/glacier-warlord/"><img src="assets/shaders/glacier-warlord.webp" alt="" width="150"><br><sub>Glacier Warlord</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/glitch-runner/"><img src="assets/shaders/glitch-runner.webp" alt="" width="150"><br><sub>Glitch Runner</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/havoc-pilot/"><img src="assets/shaders/havoc-pilot.webp" alt="" width="150"><br><sub>Havoc Pilot</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ice-statue/"><img src="assets/shaders/ice-statue.webp" alt="" width="150"><br><sub>Ice Statue</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/jade-empress/"><img src="assets/shaders/jade-empress.webp" alt="" width="150"><br><sub>Jade Empress</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/moon-empress/"><img src="assets/shaders/moon-empress.webp" alt="" width="150"><br><sub>Moon Empress</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/obsidian-titan/"><img src="assets/shaders/obsidian-titan.webp" alt="" width="150"><br><sub>Obsidian Titan</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/porcelain-dynasty/"><img src="assets/shaders/porcelain-dynasty.webp" alt="" width="150"><br><sub>Porcelain Dynasty</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/spectra-idol/"><img src="assets/shaders/spectra-idol.webp" alt="" width="150"><br><sub>Spectra Idol</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/storm-titan/"><img src="assets/shaders/storm-titan.webp" alt="" width="150"><br><sub>Storm Titan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/sugar-glass/"><img src="assets/shaders/sugar-glass.webp" alt="" width="150"><br><sub>Sugar Glass</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/thunder-empress/"><img src="assets/shaders/thunder-empress.webp" alt="" width="150"><br><sub>Thunder Empress</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/void-empress/"><img src="assets/shaders/void-empress.webp" alt="" width="150"><br><sub>Void Empress</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/void-guardian/"><img src="assets/shaders/void-guardian.webp" alt="" width="150"><br><sub>Void Guardian</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/winter-warlock/"><img src="assets/shaders/winter-warlock.webp" alt="" width="150"><br><sub>Winter Warlock</sub></a></td>
</tr>
</table>

### Fans

<table>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/abyss-fan/"><img src="assets/shaders/abyss-fan.webp" alt="" width="150"><br><sub>Abyss Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/fire-fan/"><img src="assets/shaders/fire-fan.webp" alt="" width="150"><br><sub>Fire Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/frostbloom-fan/"><img src="assets/shaders/frostbloom-fan.webp" alt="" width="150"><br><sub>Frostbloom Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/legendary-weapon/"><img src="assets/shaders/legendary-weapon.webp" alt="" width="150"><br><sub>Legendary Weapon</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/moonsilk-fan/"><img src="assets/shaders/moonsilk-fan.webp" alt="" width="150"><br><sub>Moonsilk Fan</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/peacock-fan/"><img src="assets/shaders/peacock-fan.webp" alt="" width="150"><br><sub>Peacock Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/phoenix-fan/"><img src="assets/shaders/phoenix-fan.webp" alt="" width="150"><br><sub>Phoenix Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/sakura-fan/"><img src="assets/shaders/sakura-fan.webp" alt="" width="150"><br><sub>Sakura Fan</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/thunderclap-fan/"><img src="assets/shaders/thunderclap-fan.webp" alt="" width="150"><br><sub>Thunderclap Fan</sub></a></td>
</tr>
</table>

### Bows and staffs

<table>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/blood-moon-staff/"><img src="assets/shaders/blood-moon-staff.webp" alt="" width="150"><br><sub>Blood Moon Staff</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/chrono-staff/"><img src="assets/shaders/chrono-staff.webp" alt="" width="150"><br><sub>Chrono Staff</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/constellation-bow/"><img src="assets/shaders/constellation-bow.webp" alt="" width="150"><br><sub>Constellation Bow</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/dawnbringer-scepter/"><img src="assets/shaders/dawnbringer-scepter.webp" alt="" width="150"><br><sub>Dawnbringer Scepter</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/forest-bow/"><img src="assets/shaders/forest-bow.webp" alt="" width="150"><br><sub>Forest Bow</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/glacial-bow/"><img src="assets/shaders/glacial-bow.webp" alt="" width="150"><br><sub>Glacial Bow</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/hollow-bow/"><img src="assets/shaders/hollow-bow.webp" alt="" width="150"><br><sub>Hollow Bow</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/soulfire-scepter/"><img src="assets/shaders/soulfire-scepter.webp" alt="" width="150"><br><sub>Soulfire Scepter</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/stormstring/"><img src="assets/shaders/stormstring.webp" alt="" width="150"><br><sub>Stormstring</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/sunpiercer-bow/"><img src="assets/shaders/sunpiercer-bow.webp" alt="" width="150"><br><sub>Sunpiercer Bow</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/tidecaller-staff/"><img src="assets/shaders/tidecaller-staff.webp" alt="" width="150"><br><sub>Tidecaller Staff</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/verdant-bow/"><img src="assets/shaders/verdant-bow.webp" alt="" width="150"><br><sub>Verdant Bow</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/void-staff/"><img src="assets/shaders/void-staff.webp" alt="" width="150"><br><sub>Void Staff</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/winterheart-scepter/"><img src="assets/shaders/winterheart-scepter.webp" alt="" width="150"><br><sub>Winterheart Scepter</sub></a></td>
</tr>
</table>

### Vehicles and places

<table>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/aether-orrery/"><img src="assets/shaders/aether-orrery.webp" alt="" width="150"><br><sub>Aether Orrery</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/chameleon-racer/"><img src="assets/shaders/chameleon-racer.webp" alt="" width="150"><br><sub>Chameleon Racer</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/ember-hollow/"><img src="assets/shaders/ember-hollow.webp" alt="" width="150"><br><sub>Ember Hollow</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/enchanted-mushrooms/"><img src="assets/shaders/enchanted-mushrooms.webp" alt="" width="150"><br><sub>Enchanted Mushrooms</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/frozen-relic/"><img src="assets/shaders/frozen-relic.webp" alt="" width="150"><br><sub>Frozen Relic</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/gridline-racer/"><img src="assets/shaders/gridline-racer.webp" alt="" width="150"><br><sub>Gridline Racer</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/inferno-hotrod/"><img src="assets/shaders/inferno-hotrod.webp" alt="" width="150"><br><sub>Inferno Hotrod</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/lantern-night/"><img src="assets/shaders/lantern-night.webp" alt="" width="150"><br><sub>Lantern Night</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/liquid-chrome/"><img src="assets/shaders/liquid-chrome.webp" alt="" width="150"><br><sub>Liquid Chrome</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/living-world/"><img src="assets/shaders/living-world.webp" alt="" width="150"><br><sub>Living World</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/mycelium-dream/"><img src="assets/shaders/mycelium-dream.webp" alt="" width="150"><br><sub>Mycelium Dream</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/neon-car/"><img src="assets/shaders/neon-car.webp" alt="" width="150"><br><sub>Neon Car</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/neon-citadel/"><img src="assets/shaders/neon-citadel.webp" alt="" width="150"><br><sub>Neon Citadel</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/neon-hex-racer/"><img src="assets/shaders/neon-hex-racer.webp" alt="" width="150"><br><sub>Neon Hex Racer</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/singularity/"><img src="assets/shaders/singularity.webp" alt="" width="150"><br><sub>Singularity</sub></a></td>
</tr>
<tr>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/sun-engine/"><img src="assets/shaders/sun-engine.webp" alt="" width="150"><br><sub>Sun Engine</sub></a></td>
<td align="center" width="20%"><a href="https://learn.yotsubashader.com/en/examples/winter-kingdom/"><img src="assets/shaders/winter-kingdom.webp" alt="" width="150"><br><sub>Winter Kingdom</sub></a></td>
</tr>
</table>

</details>

## Support the project

YotsubaShader is free and open source under the MIT license. If it saves you time or you want to see it grow, you can support its development with a donation:

- **[GitHub Sponsors](https://github.com/sponsors/KMemphis):** one-time or monthly.
- **[Ko-fi](https://ko-fi.com/YOUR_USERNAME):** one-time, no GitHub account needed.

Donations help pay for the time spent on the compiler, new targets, engine plugins and documentation. They are entirely optional: every feature stays available to everyone.

Can't donate? Starring the repository, reporting bugs and sharing the project help too.

<details>
<summary>Versión en español</summary>

YotsubaShader es gratuito y de código abierto bajo la licencia MIT. Si te ahorra tiempo o quieres verlo crecer, puedes apoyar su desarrollo con una donación:

- **[GitHub Sponsors](https://github.com/sponsors/KMemphis):** única o mensual.
- **[Ko-fi](https://ko-fi.com/YOUR_USERNAME):** única, sin necesidad de una cuenta de GitHub.

Las donaciones ayudan a costear el tiempo dedicado al compilador, los nuevos targets, los plugins para engines y la documentación. Son totalmente opcionales: todas las funciones seguirán disponibles para todos.

¿No puedes donar? Darle una estrella al repositorio, reportar errores y compartir el proyecto también ayuda.

</details>

## Example

The same shader written in two styles. Both compile to any target.

**HLSL style**

```csharp
using YotsubaShader.Language;
using YotsubaShader.HlslSyntax;
using YotsubaShader.HlslSyntax.Types;
using YotsubaShader.HlslSyntax.Resources;
using static YotsubaShader.HlslSyntax.Methods.Constructors;

namespace MyShaders;

public struct Globals
{
    public float2 Resolution;
}

public struct VertexOutput
{
    [SV_Position]
    public float4 Position;
}

public class Gradient
{
    [cbuffer, register(RegisterPrefix.b, 0)]
    public Globals Params;

    [ShaderStage(Stage.Vertex)]
    public VertexOutput Vertex([SV_VertexID] uint id)
    {
        float4 position;
        position.X = ((id << 1) & 2) * 2.0f - 1.0f;
        position.Y = (id & 2) * 2.0f - 1.0f;
        position.Z = 0.0f;
        position.W = 1.0f;

        VertexOutput output;
        output.Position = position;
        return output;
    }

    [ShaderStage(Stage.Fragment)]
    [return: SV_Target]
    public float4 Fragment([SV_Position] float4 fragCoord)
    {
        return float4(fragCoord.X / Params.Resolution.X, fragCoord.Y / Params.Resolution.Y, 0.5f, 1.0f);
    }
}
```

**GLSL style**

```csharp
using YotsubaShader.Language;
using YotsubaShader.GlslSyntax;
using YotsubaShader.GlslSyntax.Types;
using YotsubaShader.GlslSyntax.Resources;
using static YotsubaShader.GlslSyntax.Methods.Constructors;

namespace MyShaders;

public struct Globals
{
    public vec2 Resolution;
}

public struct VertexOutput
{
    [gl_Position]
    public vec4 Position;
}

public class Gradient
{
    [uniform, layout(0, 0)]
    public Globals Params;

    [ShaderStage(Stage.Vertex)]
    public VertexOutput Vertex([gl_VertexIndex] uint id)
    {
        vec4 position;
        position.X = ((id << 1) & 2) * 2.0f - 1.0f;
        position.Y = (id & 2) * 2.0f - 1.0f;
        position.Z = 0.0f;
        position.W = 1.0f;

        VertexOutput output;
        output.Position = position;
        return output;
    }

    [ShaderStage(Stage.Fragment)]
    public vec4 Fragment([gl_FragCoord] vec4 fragCoord)
    {
        return vec4(fragCoord.X / Params.Resolution.X, fragCoord.Y / Params.Resolution.Y, 0.5f, 1.0f);
    }
}
```

**Compile it**

```bash
dotnet tool install -g YotsubaShader.Compiler.CLI

yotsuba compile MyShaders/MyShaders.csproj --target spirv --target glsl --target hlsl --output out
```

```text
MyShaders/out/MyShaders/
├── Gradient.spv              # SPIR-V, every stage in one file
├── Gradient.Vertex.glsl
├── Gradient.Fragment.glsl
├── Gradient.Vertex.hlsl
└── Gradient.Fragment.hlsl
```

Engine targets are plugins: `yotsuba plugin install godot`, then `--target godot`.

## Use it from your C# project

Instead of writing files, `yotsuba add` embeds the compiled shaders in your project, so your program asks for them by name and the C# compiler checks the name.

```bash
yotsuba add MyShaders/MyShaders.csproj --target spirv
```

This writes `YotsubaShader.g.cs` next to the `.csproj`. Every shader class gets extension methods that return the compiled shader:

```csharp
using YotsubaShader;
using YotsubaShader.Language;
using MyShaders;

var gradient = new Gradient();

byte[] spirv = gradient.ToSpirV();                    // Vulkan
string vertex = gradient.ToGlsl(Stage.Vertex);        // OpenGL
string fragment = gradient.ToGlsl(Stage.Fragment);
string hlsl = gradient.ToHlsl(Stage.Fragment);        // DirectX
```

Nothing is read from disk at run time: the shaders are embedded in the generated file. If you rename or delete `Gradient`, your program stops compiling until you fix the calls.

Engine plugins add their own method. For example, with `--target monogame`:

```csharp
byte[] effect = gradient.ToMGFX(MonoGamePlatform.DesktopGL);
```

To run `add` automatically on every build, see the [`add` reference](https://learn.yotsubashader.com/en/reference/add/).

## Get started

- **[Yotsuba Shader Hub](https://github.com/KMemphis/YotsubaShader/releases/latest):** desktop app with guided setup, 100 example shaders and a live preview.
- **[Documentation](https://learn.yotsubashader.com):** tutorial, attribute reference, CLI and plugins.
- **AI assistants:** `yotsuba mcp` starts a built-in MCP server.

## Build from source

Requires the .NET 8 SDK.

```bash
git clone --recurse-submodules https://github.com/KMemphis/YotsubaShader.git
dotnet build YotsubaShader.sln
```

## About this project and AI

**This project was not created by AI.** Its author, the copyright holder, is an expert in the SPIR-V format. It began as an experiment: could an API for building SPIR-V by calling C# functions work? The goal was a set of helper methods to create variables, methods, stages and types in SPIR-V. Along the way a bigger question came up: *what if I try to compile C# to SPIR-V?*

The author is Dominican and their native language is Spanish, not English. To reduce spelling mistakes, **commit messages are generated by AI**. The code itself is developed the classic way. AI plays a secondary role, limited to chores that add no value, such as reorganizing folders, adding copyright headers to every file and cleaning up the repository.

The creator's position on AI is to try not to use it to write code, but only as a source of consultation and research for building plugins that let Yotsuba Shader compile to non-standard targets, such as commercial game engines.

**The one exception is the Godot plugin, which is vibe-coded.** It came out of an experiment that required fast iteration to see whether it was worth it, since Godot uses an altered GLSL format. Its code was carefully reviewed before being included.

<details>
<summary>Versión en español</summary>

**Este proyecto no fue creado por IA.** Su autor, el titular del copyright, es un experto en el formato SPIR-V. Todo empezó como un experimento: ¿era posible crear una API para construir SPIR-V llamando funciones en C#? La meta era crear métodos *helpers* para crear variables, métodos, stages y tipos en SPIR-V, pero al final surgió la pregunta: *¿y si trato de compilar C# a SPIR-V?*

El autor es dominicano y su lenguaje nativo es el español, no el inglés. Para reducir las faltas de ortografía, **los mensajes de commit son generados por IA**. En cuanto al código, se mantiene el desarrollo clásico, y la IA pasa a un segundo plano, limitándose a tareas secundarias que no aportan valor, como reorganizar carpetas, agregar el copyright a cada uno de los archivos, limpiar el repositorio, etc.

La posición del creador sobre el uso de la IA es tratar de no usarla para escribir código, sino solo como fuente de consulta e investigación para añadir plugins para que Yotsuba Shader pueda compilar a destinos no estándar, como los game engines comerciales.

**El plugin de Godot es el único *vibe-coded*.** Fue parte de un experimento donde se requería iterar para ver si valía la pena, ya que usa un formato GLSL alterado. Su código fue revisado minuciosamente antes de incluirlo.

</details>

## Contributing

Contributions are welcome. For design changes, open an issue first with the problem, your proposal and a motivating shader example. See [CONTRIBUTING.md](CONTRIBUTING.md).

**This project will not accept vibe-coded contributions.** You may use AI to learn and expand your knowledge before proposing a solution in a commit. The shader world is a niche, and it is understandable that there are no free experts available to teach you. But AI is there to help you learn, not to do the work for you. It is your responsibility.

<details>
<summary>Versión en español</summary>

**Este proyecto no aceptará código *vibe-coded* por IA.** Puedes usarla para aprender y ampliar tu conocimiento antes de proponer una solución en un commit, ya que es entendible que el mundo de los shaders es un nicho y no hay expertos gratuitos disponibles para enseñarte, pero no para que ella haga el trabajo por ti. Es tu responsabilidad.

</details>

## License

[MIT](LICENSE). Third-party notices in [NOTICE](NOTICE). The name and logo are not covered by the license; see [assets/README.md](assets/README.md).

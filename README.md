![Witswall loading screen: a castle under a hexagonal shield as spiked drones attack](Assets/Resources/WitswallLoading.png)

# Witswall

**Hold the castle. Nothing reaches the core.**

Witswall is a top-down arena defense game made with Unity. You fight around a three-gated keep while waves of armed hunters push toward the circle at its center. Aim and fire, pick the right ammo, raise the shield, call out soldiers, and survive as the battlefield reshapes itself every wave.

In the code and editor menus the project also goes by **Rampart Rumble**.

## How to lose

- **Core breached:** any enemy reaches the circle at the center of the castle.
- **Hull breach:** you run out of lives.

Retrying restarts from your last checkpoint: wave 1, 6, 11 and so on.

## Controls

### Desktop

| Action | Input |
| --- | --- |
| Move | `W` `A` `S` `D` or arrow keys |
| Aim | Mouse |
| Fire | Left click (hold to keep firing) |
| Choose ammo | `1` to `6`, or `1` `U` `I` `J` `K` `L` |
| Deploy soldiers (wave 3+) | `7` or `Space`, then click a gate |
| Pause / resume | `Esc` (the on-screen button also pauses) |
| Menu (pauses the run) | Gear button at the top right |
| Screen shake: full / low / off | `V` on the title, menu or game over screen |

### Phones and tablets

Drag the stick to move and touch the arena to aim and fire. Tap a skill and then aim, or drag it onto a target. Beacon casts as soon as you tap it.

## Arsenal

Ballista is unlimited. Every other ammo holds 3 uses, and one use comes back after each reload.

| | Ammo | Key | What it does | Reload | Leader damage |
| :---: | --- | :---: | --- | :---: | :---: |
| <img src="Assets/Resources/SkillIcons/Ballista.png" width="40" alt=""> | **Ballista** | `1` | Basic bolt that ricochets once off obstacles | none | 1 |
| <img src="Assets/Resources/SkillIcons/Cannon.png" width="40" alt=""> | **Cannon** | `U` | Fast shot that pierces through enemies | 3.5 s | 2 |
| <img src="Assets/Resources/SkillIcons/Mortar.png" width="40" alt=""> | **Mortar** | `I` | Explodes on impact and hits everything in the blast | 5 s | 3 |
| <img src="Assets/Resources/SkillIcons/Frost.png" width="40" alt=""> | **Frost** | `J` | Spread of five bolts | 4 s | 1 per bolt |
| <img src="Assets/Resources/SkillIcons/Tesla.png" width="40" alt=""> | **Tesla** | `K` | Freezes enemies in an area; leaders resist | 6 s | 0 |
| <img src="Assets/Resources/SkillIcons/Beacon.png" width="40" alt=""> | **Beacon** | `L` | Restores the shield and blasts enemies away from the core | 9 s | 0 |

## Staying alive

**Shield.** A ring around the core that stops enemy fire and bounces enemies back. It lasts 5 seconds, or less if it takes too much damage. After a 10 second cooldown, your next 7 shots raise it again.

**Soldiers.** From wave 3, each of the three gates can send out 3 soldiers, who take 3 hits each. They fire the ammo you have equipped when you deploy them (Ballista if that is Beacon). Each gate has its own 120 second cooldown.

**Lives.** You start with 3 and can hold 5. Clearing a wave restores one, and kills sometimes drop a first-aid kit that disappears after 15 seconds.

**Combos.** Kills within 2.4 seconds of each other build a multiplier. Leaders are worth five times as much.

## Enemies

Regular hunters die to any hit. They come with siege guns, beam emitters, arc towers and frost turrets (which slow you). Fast ones carry flame turrets or spikes, and spiked enemies dash at you after a short warning.

**Leaders** arrive from wave 4. They have health bars, grow tougher every wave, and come in four kinds: Siege Gun, Rocket Launcher, Mortar Launcher and Spike Launcher. Up to three can attack at once.

## Battlefields

Each wave brings a new obstacle layout and color theme. There are 16 layouts, and later passes through the list mirror them:

Classic · Pillars · Crossfire · Twin Rings · Slalom · Chevrons · Saltire · Bunkers · Spiral · Labyrinth · Pinwheel · Diamond · Islands · Rooms · Comb · Diagonals

## Getting started

**You need:** Unity **6000.3.15f1** (install it through Unity Hub).

1. In Unity Hub, choose **Add project from disk** and select this folder.
2. Open `Assets/Scenes/Rampart Rumble.unity`.
3. Press **Play**, press **Enter the Arena** and defend the castle.

Your best score and screen shake setting are saved between sessions.

## Building for mobile

First add Android or iOS Build Support to your Unity install in Unity Hub.

| Target | Menu | Output |
| --- | --- | --- |
| Android (ARM64, Android 7.1+) | **Rampart Rumble → Build → Android APK** | `Builds/Android/Witswall.apk` |
| iOS (15.0+) | **Rampart Rumble → Build → iOS Xcode Project** | `Builds/iOS` |

The iOS output has to be opened in Xcode on a Mac to be signed and installed.

## Project layout

```
Assets/
├── Scripts/
│   ├── Game/        Game loop, player, enemies, bolts, weapons, HUD, pause, touch input
│   └── Core/        Drawing, arena geometry, wave layouts, pathfinding, sound
├── Editor/          Rampart Rumble menu: scene baking and mobile builds
├── Scenes/          Rampart Rumble.unity
├── Resources/       Art and shader loaded at runtime
├── Images/          Source art for units, icons and background
└── ArcLance/        Generated sprites and materials (written by baking)
```

## Tweaking the game

Select the **Game** component in the scene to adjust the shield, lives, enemy speed, screen shake and every ammo type in the Inspector. **Reset Ammo To Defaults** restores the original weapon values.

The same Inspector has buttons to preview the arena in Edit Mode or bake it into the scene.
"# Witswall" 

<table>
<thead>
  <tr>
    <th>Version</th>
    <th>Changes</th>
  </tr>
</thead>
<tbody>
  <tr>
    <td>1.1.8</td>
    <td>
    <ul>
      <li>Settings panel (F7) is translated: setting names, descriptions and choices follow the game language (9 languages).</li>
      <li>Settings panel is larger.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.7</td>
    <td>
    <ul>
      <li>The car and 4x4 now smash tree stumps from mods that name them "Stump" (such as RtDBiomes), not just vanilla stumps.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.6</td>
    <td>
    <ul>
      <li>Valheim 1.0.32 update.</li>
      <li>Code refinement.</li>
      <li>Asset Bundles rebuilt with Unity 6000.0.85f2.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.5</td>
    <td>
    <ul>
      <li>The airship's propeller sound is now read straight from the mod, instead of being written to BepInEx's cache and loaded from there with a web request.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.4</td>
    <td>
    <ul>
      <li>New: the cars pick up what drops from the trees, logs, stumps and stone they smash and the creatures they run over, straight into their chest. Anything that doesn't fit stays on the ground. Each car's Collect Smashed Drops setting turns it off (synced from the server).</li>
      <li>New: map pins for every vehicle, with its own icon and name. On a server you see the ones you have been near, where you last saw them. Each kind can be turned off, or shown only for the ones you built, in the new Map Pins section. The server can turn them off for everyone with Allow Map Pins.</li>
      <li>New: Chest Width and Chest Height settings for each car's chest (by default 6x4 on the two-seat car and the 4x4, 6x2 on the one-seat car). Shrinking a chest loses nothing: items move to free slots, and the chest keeps extra rows while it needs them.</li>
      <li>New: Headlight Range and Headlight Spot Angle settings for each vehicle (30 metres and 30 degrees by default, as before; synced from the server).</li>
      <li>New: the YabbaDoo Airship. Take the captain's seat and press Space once to take off; Space climbs, Ctrl comes down, W/S faster or slower (down to a hover), A/D turn, even in place. Let go and it holds its height. It stays level, so others can climb its ladders and stand on the deck or sit in its two passenger seats while it flies, and it has a chest. It lands on the ground or the water, and sails on the water like a boat (W/S, A/D; S backs up). With no one at the controls it sinks gently down by itself. Built near a workbench for 30 Wood, 20 Leather Scraps and 2 Iron by default; it runs on Black Cores (5 to a tank, 1500 metres each) and refuels from its 6x2 chest. Its cost, crafting station, speeds, fuel and chest size are in the new Airship section (synced from the server). It gets a map pin like the other vehicles (Map Pins, Airships).</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.3</td>
    <td>
    <ul>
      <li>Valheim 1.0.30 font fix.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.2</td>
    <td>
    <ul>
      <li>Valheim 1.0.30 update.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.1</td>
    <td>
    <ul>
      <li>Removed Nexus links.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.1.0</td>
    <td>
    <ul>
      <li>Updated readme and links.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.9</td>
    <td>
    <ul>
      <li>New: the YabbaDoo Glider, a hang glider you craft at a workbench and wear on your back (cape slot). Run and press Space twice to lift off; W/S faster or slower, A/D turn, Space climb, left Ctrl dive. It holds its height when you let go, stalls when too slow and lands you when slow near the ground. Your hands hold its grips and your legs are raised, and other players see it.</li>
      <li>No fall damage while wearing the glider.</li>
      <li>New: the YabbaDoo 4x4, a rugged two-seat car with a chest, the car's handbrake, horn and lights, and it drives on water and smashes trees and stone. It costs 30 Wood, 30 Stone, 8 Leather Scraps and 8 Iron at a forge, runs on Black Cores and has its own settings in a new 4x4 section.</li>
      <li>New: a Glider section in the settings: Cruise Speed, Top Speed, Cost and Crafting Station.</li>
      <li>If you log out while gliding you come back on the ground below, or on the nearest land if you were over the sea.</li>
      <li>Controller support for the vehicles and the glider: D-pad down is the horn, the left bumper with Y picks a vehicle up to move it, the game's rotate controls turn it, and the glider flies with the left stick, Jump to climb and a held Crouch to dive. The on-screen hints show controller buttons when you use one.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.8</td>
    <td>
    <ul>
      <li>Updated readme and links.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.7</td>
    <td>
    <ul>
        <li>New setting, Lean Camera On Bike (General Settings): turn it off to keep the camera level while riding the bike, with the game's camera tilt on. The bike and rider still lean.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.6</td>
    <td>
    <ul>
        <li>Re-built for Valheim 1.0.21.</li>
    </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.5</td>
    <td>
        <ul>
            <li>Updated F7 control panel.</li>
        </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.4</td>
    <td>
        <ul>
            <li>Fixed "Not fixing potential mock references for field Dictionary`2 : Dictionary is not supported" warnings filling the log while the game loads the vehicles.</li>
        </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.3</td>
    <td>
        <ul>            
            <li>Added a bike with its own driving and building settings, in a new Bike section of the settings: speeds, acceleration, turning, grip, running over creatures, moving, cost and crafting station. By default it is a little slower than the car, and costs 8 Wood, 10 Stone and 2 Iron.</li>
            <li>The bike does not drive on water: in deep water it floats and stalls.</li>
            <li>The bike does not smash trees or stone, but it can still run creatures over if Run Over Creatures is on.</li>
            <li>Space pulls a wheelie on the bike instead of the handbrake: hold it while riding forward and the front wheel comes up, let go and it drops back down.</li>
            <li>The bike has softer suspension that soaks up bumps, and no reversing beep.</li>
            <li>Added YabbaDoo Car I, a one-seat car with the car's handbrake, horn, lights and chest, and its own driving and building settings in a new Single Seat Car section. Like the bike it does not drive on water or smash trees and stone, but it can run creatures over if Run Over Creatures is on. By default it drives like the car, and costs 14 Wood, 14 Stone, 4 Leather Scraps and 3 Iron at a forge.</li>
            <li>Added a Horn Sound setting for each vehicle (car, one-seat car and bike): keep the built-in horn or pick one of six new recorded horns. A recorded horn plays from the start when you press H, repeats while you hold it, and finishes when you let go. It is synced from the server, so everyone hears the same horn.</li>
            <li>The settings are rearranged: each vehicle has a section of its own (Bike, Two Seat Car and Single Seat Car), and the car's Driving and Building settings are now together in Two Seat Car. Settings you had changed are carried over to their new places the first time the game starts.</li>
            <li>The vehicles now run on fuel: Resin for the bike, Surtling Cores for the one-seat car and Black Cores for the two-seat car. Add it with Shift+E on the vehicle, or by using the item on it from the hotbar. Driving burns it by the distance (coasting and standing still use none); out of fuel a vehicle only rolls and brakes. A fuel gauge shows beside the speedometer, and each vehicle has Fuel Item, Fuel Capacity and Distance Per Fuel settings (Fuel Item None drives without fuel). Vehicles already built start with an empty tank.</li>
            <li>The two cars refuel themselves from their own chest: keep their fuel in it and they top the tank up as it empties (never while someone has the chest open). Can be turned off with each car's Refuel From Chest setting.</li>
        </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.2</td>
    <td>
        <ul>
            <li>Fixed the car missing from the hammer for some players, with "Failed to clone prefab, name already exists: mm_flintstone_car" and an error in the log (it depended on what other mods had loaded first).</li>
            <li>Added the YabbaDoo Bike (Transport tab, near a stonecutter by default): one seat, the car's controls, lights, handbrake and speedometer, a higher horn and reversing beep, handlebars that turn as you steer, and it leans into the turns. New settings: Building → Bike Cost and Bike Crafting Station.</li>
        </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.1</td>
    <td>
        <ul>
            <li>Fixed light flicker at night.</li>
            <li>Fixed Magic Mike's Mod Settings (F7) not saving: settings changed in the panel were lost when the game was closed. Changed server-synced settings are now also sent on to the other players when the panel closes.</li>
            <li>Added a handbrake: hold Space (your jump key) while driving. Pull it while turning at speed and the car slides round. Jump no longer gets the driver out: use E (passengers can still jump out).<br>
            Added skid marks: the handbrake leaves marks on the ground that fade away after 30 seconds.<br>
            New setting: Driving → Handbrake Grip (how far it slides on the handbrake).<br>
            New setting: Building → Crafting Station (which station the car must be built near: Forge by default, or None to build it anywhere).</li>
        </ul>
    </td>
  </tr>
  <tr>
    <td>1.0.0</td>
    <td>
        <ul>
            <li>Initial release</li>
        </ul>
    </td>
  </tr>
</tbody>
</table>

# Building a cutscene in Steps

## Try the HUB example

Enter Play Mode in HUB and walk onto **HUB Cutscene Test Trigger** at (0, 6, 45). The trigger is tagged EditorOnly. The sample uses two shots, a short player path and two dialogue branches. Its document is **Assets/Documents/Dialogue/HUB Cutscene Test.csv**.

**The view** ends on index 3 and uses the second segment's default camera end. **The path** ends on index 4 and uses a lower shot from the other side. In **Cut Scene Camera Movement → Dialogue End Overrides**, enter the previous segment's final column A index and a destination. The camera uses its normal end pose for any unmatched index. Give each choice a different F-marked ending if you want distinct shots.

**CM_Cutscene** is a child of CutscenesManager on the MapInfo prefab. Leave its Cinemachine Camera component disabled outside playback. The manager enables it under black and uses the existing Brain to render its view. Camera poses in the list are in world space. Use the child to frame a shot and transfer its world position and rotation into the segment. Its lens settings apply to the cutscene independently of CM_Main.

Open the level and expand **MapInfo → CutscenesManager**. Edit the scene instance so that actor references and camera positions stay local to that level. The manager and trigger script are already attached to their prefabs.

## First sequence

1. Add a **Cut Scenes List** entry. Choose a trigger key unique across the game, other than None. Place a **CutsceneTrigger** prefab on a walkable tile and select the same key. Each key can complete once per game, including HUB_Test.
2. Add two entries in **Cutscene Segment List**. In the first, copy a world position and Euler rotation into Camera Start. Set Camera End four blocks away and Camera Speed to 2. This shot lasts two seconds.
3. In the same segment add one movement entry, set **Moveable Entity** to 0, set Wait Time Movement to 0.5 and add Forward, Forward, Right, Turn Left to Character Movement. Leave Spawn Location at zero. Choose a clear path above solid ground.
4. Add a Function Call with Wait Time Script set to 1. Drag a lamp GameObject into its UnityEvent, choose GameObject.SetActive and leave the checkbox clear. The lamp turns off halfway through the shot.
5. In segment two check **Start Camera Pos Rot From Last**. Leave Camera Speed at zero to hold the view. Assign the CSV on the parent cutscene and set Dialogue Segment No to the first marked index. Select Speaker Name or drag the speaking NPC component into Actor for its name and animations.
6. Open the component context menu and choose **Validate cutscenes**. Check the Console, then enter Play Mode and walk onto the trigger.

## Timing and movement

All waits are seconds from the start of that segment. During the opening blackout, the manager applies the first camera pose and each actor's first spawn position and rotation in segment one. Wait Time Movement delays the actor's actions until after the opening fade. Later spawn entries keep their scheduled timing. Independent tracks run together. Entries for the same actor run in list order, waiting until both their scheduled time and the preceding path's completion. The next segment starts when every track finishes, including the player's last dialogue confirmation.

Camera speed is blocks per second. Rotation finishes with translation. A stationary pan uses degrees per second. A blank camera entry holds the view. To continue a shot, check Start Camera Pos Rot From Last and supply the new end pose and speed.

Moveable Entity 0 always controls the spawned player. In Moveable Entities In Cut Scene, Element 0 is entity 1, Element 1 is entity 2, and so on. Leave the list empty for player-only sequences. Nonzero Spawn Location is an absolute world position. Spawn Rotation sets the world direction before the first action, including for player 0. Forward faces +Z, Backward faces −Z, Left faces −X and Right faces +X. None preserves the current facing. Position and rotation work independently. Each action uses the facing left by the previous action. Each step finishes at its destination before the next action starts. The player uses the walking speed of the block beneath them. Other entities and paths over empty space use five blocks per second. Forward, Backward, Left and Right face that direction and walk one block. Turn Left, Turn Right and Turn Around rotate in place by 90°, 90° and 180° respectively. Left is equivalent to Turn Left followed by Forward. These are authored paths without pathfinding, terrain following or step costs. Use a safe endpoint. Additional actors without Movement follow the transform path. Use events for their custom animation controllers.

A function call completes when its UnityEvent returns. For an animation or coroutine started by an event, add a second empty function call at the intended finish time to hold the segment. Avoid disabling the manager or freezing game time in an event.

## Sound

All segments share one cutscene sound. Assign a **Clip** and set **Wait Time** to delay its start. The previous clip continues until the new one starts, then the new one replaces it. With a new clip, **Wait For Stop** counts from playback start.

To carry a clip through several shots, leave **Clip** empty and **Wait For Stop** at zero in the following segments. To stop it two seconds into a later segment, leave **Clip** empty there and set **Wait For Stop** to 2. This counts from segment entry and ignores **Wait Time**. An earlier scheduled stop or the clip's natural end still takes precedence.

Enable **Wait For Completion** for a sound-only segment or to hold the shot until the sound stops. Leave it off for sounds that should continue into the next shot. The segment still waits for the scheduled start. For example, a Wait Time of 2 and Wait For Stop of 3 plays from second 2 to second 5 if the clip and cutscene last that long.

Clips play in 2D through the MapInfo Sound Output, set to Master by default. Spatial sounds and block ambience follow CM_Cutscene during playback. Both camera switches happen at silence under black. The closing fade stops all remaining cutscene clips before gameplay audio returns.

## Dialogue

Drag the speaking NPC from the scene hierarchy into **Cutscene Dialogue → Actor** on each segment. The NPC's Character Name sets the displayed name and name-box color. Its Animator handles the talking animation during typing. Column I supplies the facial animation sequence and column J supplies the body animation, using the same numbers as regular NPC dialogue. Keep the NPC active while speaking.

All lines and choices from E through F use that actor. To change speakers, start another segment with a different Actor. Leave Actor empty to use **Speaker Name** for a text-only line. The cutscene uses its own CSV and camera throughout.

Copy an NPC document, preserving the header and all 63 semicolon-separated columns. Use consecutive column A indices starting at 1. The first data row is index 1. Index 0 in the Inspector disables dialogue. Keep M and N as empty columns. Avoid embedded semicolons and line breaks.

Mark E on the first line and F on each ending line. Mark both for a single line. Use Q for a main link or leave it blank to continue in order. Choices use the primary option links in S, W, AA and AE. Keep options consecutive from option 1. Use the normal language columns. Keep each branch within the conversation and make every path reach F. A choice on an F row ends the conversation. Cutscene choices do not apply NPC stat requirements, rewards or ending values.

## Starting from save data

Choose **Trigger To Queue** on the originating MapInfo manager. Wire an existing UnityEvent to **CutSceneManager → QueueSelectedCutscene()**. The destination only needs a matching list entry. No collider is required. Use a key unique to that destination. Code can also call `QueueCutscene(key)`.

The request is stored in GameData.cutsceneFlags. After the closing fade, the manager clears the matching request and records its key in OneTimeRunData.completedCutscenes. Colliders, events and saved requests all respect this list. Interrupted requests stay pending. New Game clears the completion list and pending requests. Keep the numeric enum values stable across releases because saves use those values.

## Play Mode checks

Check the opening and closing fades, letterbox placement, final player position and step count. Try pause, movement and freecam during a shot. Advance dialogue and select options using each input device. Test a choice branch, a cutscene without dialogue, a saved request across a level load and another load after completion. Verify a normal NPC conversation still uses its own camera.

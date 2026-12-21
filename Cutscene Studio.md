# Cutscene Studio for Steps

Open **Tools → Steps → Cutscene Studio** in Edit Mode. **Library** searches saved Unity text scenes for cutscenes and shows live changes on the selected manager. Use **Rescan** after saving a different scene. Opening another level uses Unity’s usual save prompt.

## Make a first shot

1. Open a level with MapInfo. In **Setup & triggers**, choose a cutscene or click **+ New**. Pick a unique trigger key. Assign the CSV if there is dialogue.
2. Open **Cast & spawn**. Slot **0** always means the runtime player. The first authored object is **1**. Set opening positions and world directions here. Movement commands use the actor’s current facing.
3. Add a segment. In **Overview**, give it a name and add production notes. Use **Camera → Capture Scene view** for the opening and ending poses. Enter a positive speed for a move. The units are blocks per second, or degrees per second for a turn in place.
4. Open **Timeline & live preview**. Click empty space to seek. Click a bar to open its editor or drag the bar to change its delay. Overlapping paths, stage cues and function calls have separate lanes.
5. Use **Review** to find missing references, suspect overrides and document problems. Save the scene. Check the trigger in Play Mode before shipping.

## Reorder cutscenes in a level

When the level has at least two cutscenes, click **Reorder** beside **+ New** in the sidebar. Drag a row by its handle or use **Top**, **Up**, **Down** and **Bottom**. Click **Done** and save the scene. Each cutscene keeps its trigger, cast, segments and notes. Trigger keys still determine which cutscene plays. If two cutscenes share a key, the first match wins.

## Test one cutscene in Play Mode

Open one saved level, choose the cutscene and press **Test this cutscene in Play Mode** in the sidebar. A camera and a valid trigger key are required. If Unity has a different Play Mode start scene override, clear it first. The test uses the normal MapInfo startup and starts your selection during the opening black screen, even if another sequence usually plays first.

Studio starts with fresh, temporary progress. It skips the initial player spawn tutorial unless the selected sequence itself calls the player spawn intro. The Steps persistence manager bypasses the normal save file for this session. Real listeners run, so effects outside the Steps save system still apply. Use **End test** or stop Play Mode to return. Test the actual collider, queue and existing player progression separately in normal gameplay.

The live monitor lists outstanding work, including camera travel, opening and end holds, movement, dialogue input, dependencies and registered function waits. A function that starts asynchronous work must register its completion with the cutscene manager for the manager to wait for it.

## Find and edit a shot

The segment search matches names, notes, actors, lines on the active dialogue route, audio clips and function names. Combine it with track and production filters. The **×** button clears the filters and restores drag reordering. Select **≡** for compact rows.

The timeline stays under the segment editor. Select an action to adjust its delay next to the timeline. Vertical dividers in the speech bar mark individual lines. Select one to scrub to its opening. A dialogue delay applies to the conversation as a whole. Collapse **Timeline** for a compact summary.

**Overview** holds the segment name, production notes, stage and optional storyboard frame. Stages are Draft, In review, Approved and Revisit. The strip on Setup and Review shows segment lengths and opens the selected segment. The smaller strip under the editor opens the timeline at the point you clicked.

At a Studio width of 1280 or more, **Inspector** shows a shot monitor beside the segment editor. Click a cue or dialogue line to scrub to that moment. **Pop out monitor** moves the preview to its own window and works on narrower screens too.

Use **Copy track** and **Paste** between segments of the same cutscene. Movement and Functions can also **Append**. Camera copies the base motion, including camera overrides. Studio Shot effects and their listeners stay with the destination. To copy an entire shot including those effects, duplicate the segment.

## Rehearse

**Preview opening → ending** plays from the gameplay camera, fades to black, changes to the cutscene camera, then plays through to the returning gameplay view. Check **Scene entry** to begin under black. First-entry sequences use that opening automatically. **Compare cut** shows the current segment's outgoing and incoming views while paused. The arrows show world headings. The last comparison estimates the returning camera from the player prefab, final facing and optional gameplay heading. Verify camera collision, Cinemachine, audio fades and the HUD in Play Mode.

**Visibility** explains the preview's cast state at the playhead, including opening poses, inactive parents, supported show or hide actions and the return setting. It does not measure camera occlusion. The Inspector also offers this breakdown.

The **Monitor** switch shows or hides the camera image. **Pop out monitor** opens a dockable view. During segment editing, scrub its own slider while moving Scene handles. During timeline playback it follows the playhead.

**Ghosts** shows end poses while paused, with dotted movement paths in Scene view. The monitor hides the ghosts and the original cast while rendering. **Audio** auditions cutscene clips and sample player footsteps. The single preview channel prioritizes the cutscene clip. Use **Stand-in & timing assumptions** to choose a player skin, starting position, step sample, reading speed and walking speed. An authored spawn takes precedence over the stand-in position.

Use **In** and **Out** to repeat a time range, **Segment** to loop one segment and **Clear** to return to the whole sequence. Choose Free, a time grid, Frame or Cues for snapping clip delays. Hold Shift to drag freely. Frame stepping uses the selected preview frame rate. Audio plays at normal speed only. The aspect ratio and guides affect the rehearsal image only.

Turn on **Pause at choices** to pick a branch during rehearsal. Pressing Play at a choice continues down the currently selected route. The CSV stays unchanged. Use **Dialogue tree → Reset route** to return to the initial choices.

With **Manual advance** on, dialogue holds until you click Continue or an answer. Other tracks continue while you read. Studio adjusts the estimated sequence as you go. Turn manual mode off to restore reading-speed estimates. **Dialogue bounds** and **Letterbox bounds** show the space reserved for the text and nameplate. Pause on a line and choose **Norwegian + English** to compare the two layouts. The preview uses the player prefab's text and nameplate graphics, TextMesh Pro settings and cutscene offset. Check warnings for overflow, short final lines and clipping. Typing, option buttons and speaker color changes are handled in gameplay.

The estimate uses the longest parallel track or **Minimum length**, whichever is longer, then adds **Wait after all**. When **Cut when camera is last** applies, the camera cuts after 0.5 seconds and skips the final wait. A minimum length can still hold the resulting frame. Opening and closing fades are excluded from the estimate.

Player input, terrain and asynchronous work can change actual timing. Rehearsal previews animations, subtitles and selected visual effects without executing gameplay listeners. During Play Mode, Studio shows the running segment, elapsed time and outstanding tracks, including delays. Use **Pause game** and **Advance one frame** to inspect transitions.

| Shortcut | Action |
| --- | --- |
| Ctrl or Cmd + F | Search segments |
| Alt + Left or Right | Previous or next segment |
| 1 through 6 | Select a segment tab |
| Space | Play or pause the timeline |
| Comma or period | Step one frame back or forward |
| I, O, L | Set loop start, set loop end, toggle looping |
| F | Fit the timeline |

## Direct the camera

**Travel duration** sets a precise duration for a base move. Zero keeps speed-based motion. **Custom motion curve** replaces the smooth start and end switches while enabled. Keep the curve between (0, 0) and (1, 1) for continuous motion. Orbit still uses its own effect duration and radius.

The timing sentence shows how long the opening pose holds, how long travel takes and when the final hold ends. **Use speed instead** converts the current estimated travel duration to blocks per second or degrees per second. A different starting pose or branch destination can change the resulting duration.

**Frame the cast** builds a shot around one or two actors at their opening or final rehearsal positions. Choose a framing preset, adjust aim height, distance and angles, then try the pose in Scene view. **Use as start** turns off Continue last pose. **Use as end** changes the destination. These are fixed poses.

- **Edit Scene handles** enables moving and rotating poses. A carried start comes from the previous shot. **Shot presets** save relative motion, speed and easing. Apply, save or delete any preset, including the starter set.
- **Add motion & effects** opts this segment into a separate StudioShot component and a function listener on the scene manager. Studio creates these automatically. Leave that listener intact. Use **Remove effects** to detach it.
- **Curve** bends the underlying move. **Bezier** uses two handles and the default end position. **Orbit** revolves around the subject. **Follow** uses a world or subject-relative offset. Choose **Player** to resolve the spawned body, or **Object** for a scene object. Enable **Look at subject** to aim continuously.
- Camera effects start after the camera delay. Use **Match camera travel** when the effect should last through the base move. A longer effect keeps the segment open. The last lens setting carries forward until another lens change or cutscene cleanup.
- **Stage cues** use seconds from segment start. Each can depend on an object's active state. These conditions apply to the individual cue. The manager still runs the segment. Visibility, lighting, music and expression edits persist in gameplay until changed again. Add a later cue to reverse a change.

## Stage movement, sound and actions

- **Cast & spawn → Staging** shows which actors are active, which have opening poses and which segments use them. A zero position keeps the existing location unless **Place at world origin** is checked.
- **Movement** supports a wait after each turn in place and a speed multiplier. Zero keeps regular speed. Repeat applies to the action buttons. Mirror exchanges left and right, including turns. **Extend in Scene view** appends a local command when you click an adjacent disc. Select a numbered command to see its starting forward arrow in cyan. Green shows final facing. Red marks potential blockage or missing support based on nearby colliders. Verify traversal in Play Mode.
- **Dialogue** and **Functions** can wait for all movement paths to finish before counting their delay. Functions can also wait for dialogue. If both are enabled, both must finish first. **Hold after completion** starts after the listener and any registered asynchronous work finish.
- **Quick actions** finds targets for Stepellier's teleport, ability stands, torches and the player spawn intro. Choose the action and target, then use the corresponding plus button. The regular UnityEvent field remains available.
- **Previewed** covers supported visibility and light switches and Stepellier's teleport. A visual substitute shows the effect you configured. **Estimated** covers timing such as ability reveals and stage cues. **Play Mode only** means rehearsal cannot execute that listener. No arbitrary gameplay code runs during editor rehearsal.
- **Sound** trims the clip start and adjusts gain in decibels. Click the clip strip to choose a start. **Stop after** counts from playback start. With an empty clip it applies to the sound carried over from the previous segment. Editor audition uses source volume. Check the mix in Play Mode.

## Dialogue and storyboards

**Dialogue tree** reads the assigned 63-column CSV. Studio row 0 is the first data row, while document links and camera end overrides count from 1. E marks a start and F marks an end. Select an outgoing link to choose a rehearsal route. Changes here leave the source document intact.

The Dialogue tab shows speaker, opening words, Studio index and spreadsheet row including the header. Studio watches the opening translations while editing. Use **Review → Remember untracked dialogue rows** to store a baseline for existing conversations across sessions. Selecting a starting line also records it. After a CSV change, check any warnings, then use **Remember this row and its translations** to accept the new wording.

**Generate segments** appends one editable segment per checked starting row. Select the speaker and optionally the performing NPC. The CSV continues to control branches within each conversation. In the Dialogue tab, **Compare translation** shows two languages side by side for the current route.

**Storyboard → Capture storyboard** renders temporary 16∶9 thumbnails. It uses each segment's chosen frame or the opening camera hold by default. Recapture after changing a shot. **Export shot list** writes a printable, self-contained HTML file with the captured images, timing, track names, dialogue and notes. It also works without images.

## Saving and recovery

New and duplicated segments receive distinct IDs. For older levels, **Review → Assign missing segment IDs** links existing notes to stable IDs for all cutscenes on this manager. Save the scene and commit the notebook alongside it. Opening the tool alone leaves older scenes unchanged. The ID appears in Overview for team comparisons.

Scene data and optional StudioShot components use normal Unity saves. Segment names, notes and the preset library live in **ProjectSettings/StepsStudio.asset** once edited. Include that file with the scene in version control. Use Studio to reorder and duplicate segments so notes and effects follow along.

**History** stores versions locally under **Library/StepsStudio**. The first Studio edit in each 45-second window saves the previous manager list. Studio keeps 30 automatic versions per manager. Use **Save checkpoint** before major edits. Restoring replaces that manager's entire cutscene list, notes and associated effect settings. It cannot restore deleted actors, assets or changes to the CSV itself. Clearing Library removes these local versions.

# Cutscene Studio for Steps

Open **Tools → Steps → Cutscene Studio** in Edit Mode. **Library** searches saved Unity text scenes for cutscenes and shows live changes on the selected manager. Use **Rescan** after saving a different scene. Opening another level uses Unity’s usual save prompt.

## Make a first shot

1. Open a level with MapInfo. In **Setup & triggers**, choose a cutscene or click **+ New**. Pick a unique trigger key. Assign the CSV if there is dialogue.
2. Open **Cast & spawn**. Slot **0** always means the runtime player. The first authored object is **1**. Set opening positions and world directions here. Movement commands use the actor’s current facing.
3. Add a segment. In **Overview**, give it a name and add production notes. Use **Camera → Capture Scene view** for the opening and ending poses. Enter a positive speed for a move. The units are blocks per second, or degrees per second for a turn in place.
4. Open **Timeline & live preview**. Click to seek, drag a colored bar to change its delay in 0.05-second steps, or double-click it to open the corresponding editor. Overlapping paths and function calls can also be timed individually on their tabs.
5. Use **Review** to find missing references, suspect overrides and document problems. Save the scene. Check the trigger in Play Mode before shipping.

## Rehearse

The **Monitor** switch shows or hides the camera image. **Pop out monitor** opens a dockable view. During segment editing, scrub its own slider while moving Scene handles. During timeline playback it follows the playhead.

**Ghosts** shows end poses while paused, with dotted movement paths in Scene view. The monitor hides the ghosts and the original cast while rendering. **Audio** auditions cutscene clips and sample player footsteps. The single preview channel prioritizes the cutscene clip. Use **Stand-in & timing assumptions** to choose a player skin, starting position, step sample, reading speed and walking speed. An authored spawn takes precedence over the stand-in position.

The estimate uses the longest parallel track plus the wait after each segment. It excludes the opening and closing fades. Player input, terrain, custom asynchronous work and chosen dialogue routes can change actual timing. Rehearsal samples mesh animation and subtitles. It leaves gameplay, arbitrary functions and stage cues to Play Mode.

## Direct the camera

- **Edit Scene handles** enables moving and rotating poses. A carried start comes from the previous shot. **Shot presets** save relative motion, speed and easing. Apply, save or delete any preset, including the starter set.
- **Add motion & effects** opts this segment into a separate StudioShot component and a function listener on the scene manager. Studio creates these automatically. Leave that listener intact. Use **Remove effects** to detach it.
- **Curve** bends the underlying move. **Bezier** uses two handles and the default end position. **Orbit** revolves around the subject. **Follow** uses a world or subject-relative offset. Choose **Player** to resolve the spawned body, or **Object** for a scene object. Enable **Look at subject** to aim continuously.
- Camera effects start after the camera delay. Use **Match camera travel** when the effect should last through the base move. A longer effect keeps the segment open. The last lens setting carries forward until another lens change or cutscene cleanup.
- **Stage cues** use seconds from segment start. Each can depend on an object's active state. These conditions apply to the individual cue. The manager still runs the segment. Visibility, lighting, music and expression edits persist in gameplay until changed again. Add a later cue to reverse a change.

## Dialogue and storyboards

**Dialogue tree** reads the assigned 63-column CSV. Studio row 0 is the first data row, while document links and camera end overrides count from 1. E marks a start and F marks an end. Select an outgoing link to choose a rehearsal route. Changes here leave the source document intact.

**Generate segments** appends one editable segment per checked starting row. Select the speaker and optionally the performing NPC. The CSV continues to control branches within each conversation. **Storyboard → Capture opening frames** renders temporary thumbnails. Recapture after changing a shot.

## Saving and recovery

Scene data and optional StudioShot components use normal Unity saves. Segment names, notes and the preset library live in **ProjectSettings/StepsStudio.asset** once edited. Include that file with the scene in version control. Use Studio to reorder and duplicate segments so notes and effects follow along.

**History** stores versions locally under **Library/StepsStudio**. The first Studio edit in each 45-second window saves the previous manager list. Studio keeps 30 automatic versions per manager. Use **Save checkpoint** before major edits. Restoring replaces that manager's entire cutscene list, notes and associated effect settings. It cannot restore deleted actors, assets or changes to the CSV itself. Clearing Library removes these local versions.

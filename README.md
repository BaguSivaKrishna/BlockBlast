# Block Blast Unity Starter

A small, asset-free Block Blast-style puzzle prototype for Android.

## Included

- 8x8 block board
- Three random draggable pieces per deal
- Completed row and column clearing
- Combo-weighted score and saved best score
- Automatic game-over detection and restart
- Runtime-built portrait UI, so no scene or prefab setup is required

## Open and run

1. Install Unity Hub and Unity `6000.4` with **Android Build Support**, Android SDK/NDK, and OpenJDK.
2. In Unity Hub, select **Open > Add project from disk**, then choose this `BlockBlastUnity` folder.
3. Let Unity import the project.
4. Create or open any empty scene and press Play. The game bootstraps itself automatically.

## Android build

1. Open **File > Build Settings**.
2. Select **Android**, then choose **Switch Platform**.
3. In **Player Settings**, set a unique package name such as `com.yourstudio.blockpuzzle`.
4. Set the default orientation to **Portrait**.
5. Add the open scene to the build, then choose **Build And Run**.

The project intentionally contains no copied branding, graphics, sounds, or code from the commercial Block Blast game.

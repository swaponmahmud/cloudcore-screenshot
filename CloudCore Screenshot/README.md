# CloudCore Screenshot

CloudCore Screenshot is a lightweight Windows tray application by CloudCoreSoft. It replaces the normal Print Screen action with an area selector inspired by Lightshot.

## Features

- Global **Print Screen** shortcut
- Drag to select any part of the virtual desktop, then move or resize the selection
- Draw freehand or outline an area with a rectangle in one of eight colors
- Copy the selected image to the Windows clipboard
- Choose PNG or JPEG and a destination in the Windows Save As dialog
- Multi-monitor virtual desktop capture
- Runs quietly in the Windows notification area
- Starts automatically after Windows sign-in when installed
- Tray menu for capture, Desktop folder, About, and Exit
- Publisher, developer signature, and website in About

## Use

1. Run the [Windows x64 Setup EXE](https://github.com/swaponmahmud/cloudcore-screenshot/releases/latest). When Microsoft .NET Desktop Runtime 10 (x64) is missing, Setup downloads and installs it from Microsoft before installing CloudCore Screenshot. This step needs an internet connection and administrator approval.
2. Press **Print Screen**.
3. Drag over the area to capture.
4. Drag inside the selection to move it, or drag any edge or corner to resize it. Drag outside to start a new selection.
5. Choose a color with the **Color** button. Select **Pen** (**P**) or **Rectangle** (**B**), then drag inside the selection. Press **Ctrl+Z** to undo the last mark. Turn off the active drawing tool to move the selection. Marks stay over the same screen content when the selection moves.
6. Click **Copy** or **Save As**. In Save As, use **Save as type** to choose PNG or JPEG, then choose the filename and folder. Marks inside the selection are included. **Enter** copies, **S** opens Save As, and **Esc** cancels.

Save As opens on the Desktop with a timestamped filename suggestion.

## Build

From the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File '.\CloudCore Screenshot\Build.ps1'
```

The application is written to `artifacts\cloudcore-screenshot\publish-framework-dependent`. The online Setup EXE and the standalone MSI are written to `artifacts\cloudcore-screenshot\installer`. The standalone MSI requires the desktop runtime to be installed first.

## Publisher

CloudCoreSoft — <https://cloudcoresoft.com/>

The installer contains CloudCoreSoft publisher metadata. The build script produces unsigned binaries.

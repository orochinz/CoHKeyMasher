CoHKeyMasher
=============

CoHKeyMasher is a small Windows Forms utility that repeatedly sends hotbar key presses (1-0) to City of Heroes game windows. Assign a global hotkey per game window to toggle automated key mashing.

Prerequisites
- Windows with .NET Framework 4.7.2 (or higher)
- Visual Studio (for building from source) or msbuild on Windows runners

Quickstart (run)
1. Unzip `CoHKeyMasher-Release.zip` from Releases or `bin\Release`.
2. Run `CoHKeyMasher.exe` (may require Administrator to register some system hotkeys).
3. Click `Refresh Windows`, click `Set` for a window entry and press the desired modifier+key combo (Ctrl/Alt/Shift + key). The assigned hotkey will be shown.
4. Press the assigned global hotkey to toggle the masher or click `Toggle`.

Build (local)
- Using Visual Studio: open `CoHKeyMasher.sln`, set Configuration to `Release`, then Build -> Build Solution.
- CLI (Developer Command Prompt):
  msbuild CoHKeyMasher\CoHKeyMasher.csproj /p:Configuration=Release /t:Rebuild

Release artifacts
- Built release ZIP will be attached to GitHub Releases and uploaded as an artifact by CI.

Files of interest
- `CoHKeyMasher\Form1.cs` — main UI and hotkey logic
- `CoHKeyMasher\HotkeyCaptureForm.cs` — modal dialog used to capture hotkeys

License
- This repository is licensed under the MIT license (see `LICENSE`).

Contributing
- Open issues for bugs or feature requests.
- Submit pull requests against `main`.

Security
- If you discover a security issue, please open an issue or contact the maintainer.

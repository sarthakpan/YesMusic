# Building YesMusic .tpk Package

Because YesMusic is a native Tizen TV app (combining a C# NUI frontend with a C++ core interfacing with Samsung's native `esplusplayer`), building the signed `.tpk` package requires:
1. **Docker** or **WSL2 / Linux** (to cross-compile the C++ core for ARM Tizen).
2. **.NET SDK 10** (to build the C# application and pull the Tizen.NET NuGet packages).
3. **Tizen Studio CLI 6.1** with the **Samsung Certificate Extension** (`cert-add-on`) for signing.

---

### Step-by-Step Build Instructions

#### 1. Install Prerequisites on Windows / Linux / WSL
- Install **Docker Desktop** (or WSL2 with Ubuntu).
- Install **.NET SDK 10** from [Microsoft .NET downloads](https://dotnet.microsoft.com/).
- Install **Tizen Studio 6.1** (with TV Extension API 8 / Tizen 6.0) and place it in default location (`C:\tizen-studio` or `$HOME/tizen-studio`).

#### 2. Generate Samsung TV Developer Certificate
If you haven't generated a Samsung developer certificate for your TV's DUID yet:
```powershell
# Using Tizen Studio certificate manager or script:
tizen certificate --create "Your Name" --password "your_password"
```

#### 3. Build & Package
Open PowerShell in `D:\Projects\YesMusic` and run:
```powershell
# Run the packaging script
.\scripts\package.ps1
```

This will:
1. Build the C++ core (`yescore`).
2. Build the C# .NET Tizen application (`YesMusic.dll`).
3. Use Tizen Studio CLI to package and sign the application into `YesMusic.tpk`.

You can then install `YesMusic.tpk` onto your Samsung TV using Tizen Studio Device Manager or `Scripts/install-tv.ps1`.

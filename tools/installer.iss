; The Windows installer of Tileset Monk, made with Inno Setup 6 by publish.ps1 from a build of win-x64 or win-arm64:
;
;   ISCC.exe /DAppVersion=0.1.0 /DArch=x64 /DSourceDir=publish\win-x64 /DOutputDir=publish\release tools\installer.iss
;
; It installs the program and the files next to it for the user who runs it, or, when asked for, for all users (in Program
; Files, where the program folder cannot be written to: the data then goes to "TilesetMonk/data" in the user's application
; data). A start menu entry, a desktop icon if wanted, and an uninstaller.
; Also, if wanted (all ticked): projects (.tmonk) open in Tileset Monk, Tileset Monk in "Open with" for pictures, without taking
; them over, and the program folder on the PATH (of the user, or of all users), so "TilesetMonk picture.png" works in a terminal.
; The uninstaller takes them away again.
; The data folder that Tileset Monk makes next to the program is left when it is uninstalled: it holds the tilesets and
; palettes of the user

#ifndef AppVersion
  #error Give the version: /DAppVersion=0.1.0
#endif
#ifndef Arch
  #error Give the architecture: /DArch=x64 or /DArch=arm64
#endif
#ifndef SourceDir
  #error Give the folder of the build: /DSourceDir=publish\win-x64
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif

#if Arch == "x64"
  #define Architectures "x64compatible"
#elif Arch == "arm64"
  #define Architectures "arm64"
#else
  #error Arch is x64 or arm64
#endif

[Setup]
; (the same for every version and both architectures: a new version replaces the one installed)
AppId={{8C4E2D71-93B6-4F0E-A5D8-1E7B60C9F324}
AppName=Tileset Monk
AppVersion={#AppVersion}
AppVerName=Tileset Monk {#AppVersion}
AppPublisher=Lars Brandt Stisen
AppPublisherURL=https://github.com/artstisen/tileset-monk
AppSupportURL=https://github.com/artstisen/tileset-monk/issues
AppUpdatesURL=https://github.com/artstisen/tileset-monk/releases
AppCopyright=Copyright (c) 2026 Lars Brandt Stisen
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Tileset Monk
DefaultGroupName=Tileset Monk
DisableProgramGroupPage=yes
; (for the user who runs it, without administrator rights; all users can be chosen in the first dialog)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed={#Architectures}
ArchitecturesInstallIn64BitMode={#Architectures}
LicenseFile=..\LICENSE
SetupIconFile=..\src\TilesetMonk.App\Assets\TilesetMonk.ico
UninstallDisplayIcon={app}\TilesetMonk.exe
UninstallDisplayName=Tileset Monk
OutputDir={#OutputDir}
OutputBaseFilename=TilesetMonk-{#AppVersion}-win-{#Arch}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=auto
; (the PATH and the file types are told to Windows at once: a terminal opened after it, and Explorer, have them)
ChangesEnvironment=yes
ChangesAssociations=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "da"; MessagesFile: "compiler:Languages\Danish.isl"
Name: "nb"; MessagesFile: "compiler:Languages\Norwegian.isl"
Name: "sv"; MessagesFile: "compiler:Languages\Swedish.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "fi"; MessagesFile: "compiler:Languages\Finnish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
; (English in all languages of the installer, as the program)
Name: "projects"; Description: "Open projects (.tmonk) with Tileset Monk"; GroupDescription: "Tileset Monk:"
Name: "openwith"; Description: "Add Tileset Monk to ""Open with"" for pictures"; GroupDescription: "Tileset Monk:"
Name: "addtopath"; Description: "Add Tileset Monk to the PATH (TilesetMonk picture.png in a terminal)"; GroupDescription: "Tileset Monk:"

[Registry]
; HKA: the user's part of the registry, or that of all users. A project is a kind of file of Tileset Monk
; (TilesetMonk.Project), with the monk as its icon
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Project"; ValueType: string; ValueData: "Tileset Monk project"; Flags: uninsdeletekey; Tasks: projects
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Project\DefaultIcon"; ValueType: string; ValueData: "{app}\TilesetMonk.exe,0"; Tasks: projects
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Project\shell\open\command"; ValueType: string; ValueData: """{app}\TilesetMonk.exe"" ""%1"""; Tasks: projects
Root: HKA; Subkey: "Software\Classes\.tmonk"; ValueType: string; ValueData: "TilesetMonk.Project"; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: projects
Root: HKA; Subkey: "Software\Classes\.tmonk\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Project"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: projects
; "Open with" for pictures (Applications\TilesetMonk.exe: also the key Windows makes when TilesetMonk.exe of a zip is chosen in
; "Choose an app on your PC", so uninstalling takes that away too). Windows still opens pictures with the program chosen for them
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Tileset Monk"; Flags: uninsdeletekey; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\DefaultIcon"; ValueType: string; ValueData: "{app}\TilesetMonk.exe,0"; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\shell\open\command"; ValueType: string; ValueData: """{app}\TilesetMonk.exe"" ""%1"""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Picture"; ValueType: string; ValueData: "Picture (Tileset Monk)"; Flags: uninsdeletekey; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Picture\DefaultIcon"; ValueType: string; ValueData: "{app}\TilesetMonk.exe,0"; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\TilesetMonk.Picture\shell\open\command"; ValueType: string; ValueData: """{app}\TilesetMonk.exe"" ""%1"""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".png"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.png\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".jpg"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.jpg\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".jpeg"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.jpeg\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".webp"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.webp\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".bmp"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.bmp\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\Applications\TilesetMonk.exe\SupportedTypes"; ValueType: string; ValueName: ".gif"; ValueData: ""; Tasks: openwith
Root: HKA; Subkey: "Software\Classes\.gif\OpenWithProgids"; ValueType: string; ValueName: "TilesetMonk.Picture"; ValueData: ""; Flags: uninsdeletevalue; Tasks: openwith

[Files]
; (the build as publish.ps1 made it: the program, the native libraries of the window and the licenses; never a data folder)
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "data\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; (started from the start menu or the desktop, Tileset Monk takes file names without a folder from the Documents folder)
Name: "{autoprograms}\Tileset Monk"; Filename: "{app}\TilesetMonk.exe"; WorkingDir: "{userdocs}"
Name: "{autodesktop}\Tileset Monk"; Filename: "{app}\TilesetMonk.exe"; WorkingDir: "{userdocs}"; Tasks: desktopicon

[Run]
Filename: "{app}\TilesetMonk.exe"; WorkingDir: "{userdocs}"; Description: "{cm:LaunchProgram,Tileset Monk}"; Flags: nowait postinstall skipifsilent

[Code]
// The PATH the program folder is added to: the user's, or that of all users (installed for all users)
function PathKey(var Root: Integer): String;
begin
  if IsAdminInstallMode then
  begin
    Root := HKEY_LOCAL_MACHINE;
    Result := 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment';
  end
  else
  begin
    Root := HKEY_CURRENT_USER;
    Result := 'Environment';
  end;
end;

// A part of the PATH is the folder: letter case alike, with or without a "\" at the end, and in quotes or not
function IsFolder(Part, Folder: String): Boolean;
begin
  Part := Trim(Part);
  if (Length(Part) >= 2) and (Part[1] = '"') and (Part[Length(Part)] = '"') then Part := Copy(Part, 2, Length(Part) - 2);
  Result := (Part <> '') and (CompareText(RemoveBackslashUnlessRoot(Part), RemoveBackslashUnlessRoot(Folder)) = 0);
end;

// The PATH has the folder as one of its parts
function HasFolder(Path, Folder: String): Boolean;
var
  I, Start: Integer;
begin
  Result := False;
  Start := 1;
  for I := 1 to Length(Path) + 1 do
  begin
    if (I > Length(Path)) or (Path[I] = ';') then
    begin
      if IsFolder(Copy(Path, Start, I - Start), Folder) then
      begin
        Result := True;
        exit;
      end;
      Start := I + 1;
    end;
  end;
end;

// The PATH without a folder in it (as a whole part, see IsFolder)
function WithoutFolder(Path, Folder: String): String;
var
  Part, Kept: String;
  I, Start: Integer;
begin
  Kept := '';
  Start := 1;
  for I := 1 to Length(Path) + 1 do
  begin
    if (I > Length(Path)) or (Path[I] = ';') then
    begin
      Part := Trim(Copy(Path, Start, I - Start));
      Start := I + 1;
      if (Part <> '') and not IsFolder(Part, Folder) then
      begin
        if Kept <> '' then Kept := Kept + ';';
        Kept := Kept + Part;
      end;
    end;
  end;
  Result := Kept;
end;

// A folder taken out of the PATH, when it is there; the PATH is written only then (the rest of it as it is)
procedure RemoveFolder(Folder: String);
var
  Root: Integer;
  Key, Path: String;
begin
  Key := PathKey(Root);
  if RegQueryStringValue(Root, Key, 'Path', Path) and HasFolder(Path, Folder) then
    RegWriteExpandStringValue(Root, Key, 'Path', WithoutFolder(Path, Folder));
end;

// The folder of the program put at the end of the PATH, when it is not there (an installation again does not add it
// twice); the folder of an installation before, in another place, taken out
procedure AddToPath(Before: String);
var
  Root: Integer;
  Key, Path, Folder: String;
begin
  Folder := ExpandConstant('{app}');
  if (Before <> '') and (CompareText(RemoveBackslashUnlessRoot(Before), RemoveBackslashUnlessRoot(Folder)) <> 0) then
    RemoveFolder(Before);
  Key := PathKey(Root);
  if not RegQueryStringValue(Root, Key, 'Path', Path) then Path := '';
  if HasFolder(Path, Folder) then exit;
  if (Path <> '') and (Path[Length(Path)] <> ';') then Path := Path + ';';
  RegWriteExpandStringValue(Root, Key, 'Path', Path + Folder);
end;

// The folder Tileset Monk was installed in before (empty: none), read before this installation writes its own
var
  Before: String;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Root: Integer;
begin
  if CurStep = ssInstall then
  begin
    if IsAdminInstallMode then Root := HKEY_LOCAL_MACHINE else Root := HKEY_CURRENT_USER;
    if not RegQueryStringValue(Root, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8C4E2D71-93B6-4F0E-A5D8-1E7B60C9F324}_is1',
      'Inno Setup: App Path', Before) then Before := '';
  end;
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('addtopath') then AddToPath(Before);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then RemoveFolder(ExpandConstant('{app}'));
end;

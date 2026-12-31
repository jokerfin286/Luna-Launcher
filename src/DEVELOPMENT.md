# Building Luna on Windows

The target is 64-bit Windows 10 or 11 with .NET Framework 4.8 or later and the Evergreen WebView2 Runtime. Build from the unpacked `Luna-Launcher` folder with PowerShell. No administrator privileges, Node.js or .NET SDK are needed.

```powershell
.\src\Build.ps1
```

The script invokes the 64-bit Framework C# compiler, prefers pinned ZIPs in `vendor` and falls back to the local cache or a verified download, verifies the archive SHA-256 values, and embeds the UI, fonts, managed assemblies, WebView2 loader and PortableMC in `build\Luna.exe`. Set `-CachePath` to a local build cache outside the source tree to keep the tree clean. Set `-Destination` to build to a different file. Close the running launcher before replacing its executable. Include the `licenses` folder with binary distributions.

## Components and trust boundaries

- [Program.cs](native/Program.cs) loads the embedded .NET assemblies and extracts the native files to a versioned per-user directory. It compares existing files with the embedded resources. Dependencies are [PortableMC 5.0.6](https://github.com/theorzr/portablemc/releases/tag/v5.0.6) and [WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50).
- [Window.cs](native/Window.cs) serves the embedded interface from a virtual origin and accepts named messages only from its main document. The application opens no local HTTP server. Message requests contain a `serial` number and an `action`. Responses echo the serial and return a result or an error. Process events carry `eventName`. File selection and network download destinations are controlled by the native side.
- [Library.cs](native/Library.cs) owns the version 1 library JSON, profile and file operations. Instance directories use GUIDs. Settings changes use a temporary file and atomic replacement where supported. The previous manifest is retained as `library.json.bak`. Keep game data and user settings out of version control.
- [Catalog.cs](native/Catalog.cs) uses [Modrinth search](https://docs.modrinth.com/api/operations/searchprojects/) and [version metadata](https://docs.modrinth.com/api/operations/getprojectversions/). It resolves required dependencies for a version and loader, checks SHA-512 and size, stages the files and refuses to overwrite a local JAR. Local additions have no registry metadata. The resolver cannot detect every conflict between mods. User-initiated mod updates create a backup before replacing active files. [Content.cs](native/Content.cs) resolves pack downloads and checks mod availability for migrations.
- [Packs.cs](native/Packs.cs) handles a subset of the [mrpack specification](https://support.modrinth.com/en/articles/8802351-modrinth-modpack-format-mrpack). Remote files require HTTPS on cdn.modrinth.com, without redirects. Limits include 1,200 downloads, 256 MiB per download, 6,000 ZIP entries, 64 MiB per override and 512 MiB total overrides. The importer refuses absolute paths, traversal, reserved names and unsupported executable extensions. Only trusted packs should be loaded. A valid checksum establishes file identity, not author trustworthiness.
- [Engine.cs](native/Engine.cs) drives PortableMC with machine-readable events, a per-library runtime, separate Minecraft directories and Microsoft authentication. It filters raw process output and does not display JVM arguments. Keep session contents, one-time codes, usernames and logs out of reports. Do not copy the per-user session cache into builds.
- [ui](ui/) contains plain JS, CSS and HTML. The launcher owns the native state. Browser code keeps navigation and dialogs in memory. All catalog text is escaped. [Artwork](ARTWORK.md) describes the original asset prompts and local fonts.

## Luna 2.0

- [Versions.cs](native/Versions.cs) caches the Mojang manifest on disk. Loader choices come from Fabric, Quilt, Forge promotions and NeoForge metadata. The launch engine selects the build in automatic mode.
- [Tools.cs](native/Tools.cs) copies recognised instance folders and restores ZIP backups as new profiles. World-only backups omit mods. Export includes downloadable active mods and loader coordinates only. [Actions.cs](native/Actions.cs) implements the optional Luma import. No previous session cache is imported.
- [Avatar.cs](native/Avatar.cs) reads public session textures via the account UUID with a username lookup fallback. Textures are restricted to HTTPS requests to the Minecraft texture host. [extras.js](ui/extras.js) keeps the current preview in memory for up to one minute between requests.
- [Window.cs](native/Window.cs) dispatches file installation on worker tasks, marshals progress to the UI thread, and allows read-only requests during transfers. The native operation lock remains authoritative. The frontend keeps the active installation target fixed and allows viewing other profiles.
- [Integrations.cs](native/Integrations.cs) optionally sends game activity via local [Discord RPC](https://docs.discord.com/developers/topics/rpc). It requires a registered public application ID, the configured Discord CDN icon URL and a running desktop client. The public Luna ID is built in. Existing explicit IDs and the optional discord-id.txt override take precedence. The inspection build skips real Discord IPC. [ApplicationDeployment](https://learn.microsoft.com/en-us/dotnet/api/system.deployment.application.applicationdeployment) checks the ClickOnce deployment only when installed via ClickOnce. Building the portable EXE does not create, sign or publish a deployment.
- [sky.js](ui/sky.js) draws effects over local landscapes. [library.js](ui/library.js) handles profiles and versions. [extras.js](ui/extras.js) renders the skin preview, including its pixel-art default suit. Custom backgrounds and skins stay in the local application folder.

## UI and wardrobe

Static assets are extracted from embedded resources into the versioned web203 cache and served by WebView2 virtual host mapping. Only local skin and wallpaper requests use the native resource handler. Dragging starts from the title area after a small mouse movement. Navigation preserves the sidebar when configuration is unchanged.

The authenticated cape list uses the selected PortableMC UUID and Minecraft session inside the native process. The credential is sent only to the Minecraft profile endpoint. The web UI receives names and texture hashes and requests validated PNGs from the Minecraft texture host. Selection is a local preview. The software renderer tests depth at pixel centers, discards transparent overlay pixels and limits rotation updates to one per frame.

## Verification

Run from the root with PowerShell. Tests use randomly named temporary fixtures under the Windows temp directory to limit path length. Inspection uses a separate build directory, requires network access and skips Discord IPC. Both targets leave diagnostic files locally.

```powershell
.\tools\Verify.ps1
.\tools\Verify.ps1 -Network -Inspect
```

Optional layout verification requires Node.js, npm and Microsoft Edge. Run `npm ci --prefix tools --ignore-scripts` followed by `npm test --prefix tools`. The test uses synthetic profiles and saves screenshots in build/layout.

The integration tests exercise profile persistence, local files, server validation, argument construction, mock worlds and packs, remote catalog resolution, staging, basic failure recovery and desktop interactions. They do not prove successful Microsoft sign-in or gameplay. For those checks, a player who owns the game must sign in personally, launch a clean instance, then try their own trusted mods. Review the selected storage location and available space first.

## Per-user Windows installer

Run `.\src\BuildInstaller.ps1` from the repository root. This rebuilds Luna, verifies the WiX 3.14.1 binaries ZIP in `src\.build` and emits a Russian x64 MSI in `build`. WiX ICE91 warnings reflect the intentional per-user target. Keep the UpgradeCode stable across releases. Check the installed file list against `licenses` and the launcher built in the same invocation. The MSI installs a Start menu shortcut and keeps application data outside the installation tree.

## Compatibility check

Use Windows PowerShell 5.1 and `.\tools\VerifyRollback.ps1 -Previous <path-to-trusted-2.1.1-Luna.exe> -Current .\build\Luna.exe`. The script loads the library types from both assemblies, creates isolated data in the temporary directory and checks profile, effect and world preservation in both directions. This does not exercise Windows installer registration or real gameplay.

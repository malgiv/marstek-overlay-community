# Stable Windows releases

1. Set the stable version in `Directory.Build.props`, update `CHANGELOG.md`. Review the diff against the previous stable tag.
2. Run the Windows build on the candidate commit. Check startup, migration, both HUD layouts and the installer upgrade test. When the interface changes, refresh the README screenshots from the **appearance-previews** artifact. Record which station models and firmware were tested on hardware.
3. Tag that commit with the matching `vMAJOR.MINOR.PATCH` and push the tag. Wait for **Windows build** on that tag to succeed. Use the versioned Setup EXE in its **marstek-overlay-windows** artifact.
4. Create a draft GitHub Release for the tag. Attach the tested installer and include highlights, upgrade instructions and known limitations. Verify the filename, version and SHA-256 before publishing.
5. Publish the stable release as latest. The **Stable installer link** workflow adds the same file as `MarstekOverlaySetup.exe`. If the release was created by Actions and the publish event did not trigger another workflow, run **Stable installer link** manually for the latest stable release.
6. Verify the download links in both READMEs. Check the release assets and their SHA-256 digests with the command below. Both names must resolve to the tested installer.

```sh
gh api repos/malgiv/marstek-overlay-community/releases/latest --jq '.assets[] | [.name, .size, .digest]'
```

Keep previews on prerelease tags or feature branches. The permanent installer link is reserved for stable versions.

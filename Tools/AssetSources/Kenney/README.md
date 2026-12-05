# Kenney source archives

Retrieved 2026-12-02 from the author's public download flow. Both packs are CC0-1.0. User selected external assets for Roadmap02 Phase02 Step11.

- [Game Icons](https://kenney.nl/assets/game-icons): `kenney_game-icons.zip`; original license copied to `Assets/MorakMorak/Art/ThemeMedia/GameIcons-LICENSE.txt`.
- [Interface Sounds](https://kenney.nl/assets/interface-sounds): `kenney_interface-sounds.zip`; original license copied to `Assets/MorakMorak/Art/ThemeMedia/InterfaceSounds-LICENSE.txt`.
- [CC0 deed](https://creativecommons.org/publicdomain/zero/1.0/).

`manifest.json` records archive hashes, exact archive members and unchanged selected-file hashes. The ZIPs are source preservation outside Unity's Assets tree. Only two PNGs/two Ogg files and licenses are imported. Warm uses the white star and click_001; Cool uses the white medal1 and click_002. No third-party image or sound bytes were edited or synthesized.

Run `Tools/Validation/Test-PlayerThemeMedia.ps1` through the normal validation runner for source-byte equality, mappings, binary headers/duration and importer metadata. It does not import/play assets in Unity. Actual Sprite/AudioClip import and output are checked by user-run EditMode tests and Play verification.

## Public repository distribution

Both included pack licenses and official pack pages identify CC0. Public redistribution of the selected assets and source archives is permitted under CC0; they are intentionally retained for working Unity references and reproducible source-byte validation. See [third-party notices](../../../THIRD_PARTY_NOTICES.md). The manifest records provenance and does not license the project code.

## Manual export output

`Assets/MorakMorak/ThemeExports/` and its folder `.meta` are local-only manual export results and are ignored by Git. The package sources/*.bin files there are exported copies. They are distinct from the versioned product assets under `Art/ThemeMedia` / `Art/ThemeMediaV2` and the Kenney source ZIPs used for source-byte validation. Regenerate exports through the Editor when needed; keep essential automated fixtures under Tools/Validation/Fixtures.

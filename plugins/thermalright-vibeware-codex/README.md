<!-- VBWR B -->
<!-- Project: ThermalrightVibeWare | https://umbertogiacobbi.biz/vibeware/manifesto -->
<!-- Copyright (c) 2026 Umberto Giacobbi | SPDX-License-Identifier: MIT -->
<!-- VBWR E -->

# Thermalright VibeWare Codex

I use this optional local plugin to show Codex activity on my ThermalrightVibeWare screen. Its Python hook reads Codex lifecycle metadata and writes a small local state file. It sends nothing over the network, does not read transcripts, and never saves prompts, assistant replies, commands, tool arguments, or tool results.

The hook handles all 12 documented events: `SessionStart`, `SessionEnd`, `UserPromptSubmit`, `PreToolUse`, `PermissionRequest`, `PostToolUse`, `PreCompact`, `PostCompact`, `SubagentStart`, `SubagentStop`, `Stop`, and `Interrupt`. Each invocation returns `{}` so this display integration cannot approve, block, or steer Codex. On Windows, preparation references the separately installed shared Python; a standalone plugin needs Python 3.10+ (`py -3` on Windows or `python3` on Linux/macOS).

## Prepare locally

From this folder in the official source, run `py -3 -I -B install.py prepare` on Windows or `python3 -I -B install.py prepare` on Linux/macOS. On Windows, the studio's **Prepare** action and `trv codex prepare` can do this too. Preparation refreshes the bundled files in `~/.codex/plugins/thermalright-vibeware-codex` and lists the plugin in `~/.agents/plugins/marketplace.json`. It preserves other entries and backs up an existing marketplace once.

**Update to 0.1.2.** Disable the old plugin in Codex. Run the prepare command from the updated official source. Restart Codex and install or update the local plugin from the Plugins Directory. Check version 0.1.2, then review and trust its hooks. All hooks use Python's isolated mode to exclude the current project and user Python packages from imports.

On Windows, preparation records the absolute path of the shared interpreter for the hook. If that interpreter is moved, prepare the plugin again. On Linux and macOS, preparation also restricts an existing marketplace and its backup to their owner's permissions.

On Linux and macOS, activity files require an absolute path. The hook rejects symbolic links, ancestors owned by another user, and directories writable by a group or other users, including `/tmp`. Ancestors may belong to root; the three app directories must belong to the current user. Use a private state directory.

`status` checks the staged files and marketplace listing. To remove the listing, run `unlist`. Disable an active plugin inside Codex too.

Plugins containing lifecycle hooks are currently for manual local Codex desktop installation; they are not eligible for the public plugin directory. See the [Codex hooks reference](https://learn.chatgpt.com/docs/hooks) and [local plugin packaging guide](https://developers.openai.com/plugins/build/plugins).

## State for the display

The hook writes `current.json` and up to 64 `sessions/<sessionKey>.json` files under `%LOCALAPPDATA%\ThermalrightVibeWare\codex` on Windows, `~/Library/Application Support/ThermalrightVibeWare/codex` on macOS, or `${XDG_STATE_HOME:-~/.local/state}/ThermalrightVibeWare/codex` on Linux. Writes are atomic. An event is at most a few hundred bytes; hook input over 1 MiB is ignored. The UI should treat an activity timestamp older than five minutes as stale, even when `isLive` was true at the last event.

```json
{"version":1,"kind":"codex.activity","sessionKey":"opaque hash","turnKey":"opaque hash or null","event":"PermissionRequest","status":"Approval requested on PC","phase":"waiting","isLive":true,"atUtc":"2026-10-16T09:30:00.000Z","atUnixNs":1792143000000000000,"toolKind":"terminal","chatName":null}
```

`sessionKey` and `turnKey` are truncated SHA-256 hashes of the Codex identifiers. `toolKind` is a broad category such as `terminal`, `files`, or `connected-app`. Codex hooks do not provide a stable chat title; `chatName` remains null until the user sets an alias in ThermalrightVibeWare. `current.json` represents the most recent observed hook event, which may belong to a background chat rather than the foreground Codex window.

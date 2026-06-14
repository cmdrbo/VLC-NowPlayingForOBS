# VLC Now Playing for OBS

A small Windows tool that reads the currently playing media from VLC and writes it to files that can be used in OBS.

It can generate:

- `now-playing.txt` for OBS Text Sources
- `now-playing.html` for OBS Browser Sources

## Features

- Reads current VLC media through VLC Web Interface
- Supports custom output format
- Supports playlist position
- Supports refresh interval configuration
- Saves settings automatically
- Can hide file extensions using `{filename_no_ext}`
- Generates both text and HTML overlay files

## Requirements

- Windows
- VLC Media Player
- OBS Studio

The released `.exe` is self-contained and does not require installing .NET.

## VLC Setup

In VLC:

1. Open `Tools > Preferences`
2. Set `Show settings` to `All`
3. Go to `Interface > Main interfaces`
4. Enable `Web`
5. Go to `Interface > Main interfaces > Lua`
6. Set `Lua HTTP password`
7. Save and restart VLC

Default app settings:

```txt
Host: 127.0.0.1
Port: 8080
Password: obsvlc123
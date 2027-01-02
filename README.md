# Coconet Free

A small Windows app that fishes for you in Fisch. It casts, shakes and reels.

This is the full source code of the free version, so you can check for yourself what it does.

**Download the app:** [Coconet-Free.zip](https://github.com/desperate4coco/Coconet-free-Repo/releases/latest/download/Coconet-Free.zip) (always the newest version)

## What it does

- Looks at the screen to find the shake button, the reel bar and the names in your hotbar
- Moves the mouse and presses keys, like you would
- If you turn on Auto recharge: uses Enchant Relics from your inventory to refill a sovereign rod. It pastes the search text, so it uses the clipboard for a moment and then puts your text back
- Saves your settings in `settings.ini`, next to the app
- Looks on GitHub for a newer version, and asks before installing it. You can turn this off in Settings. It also still tries the old Coconet website, which is closed.

## What it doesn't do

- It doesn't read or change the game's memory
- It doesn't inject anything into Roblox
- It doesn't change Roblox's files
- It doesn't ask for your Roblox password or read your cookies

## Check it yourself

1. Open `FischMacro.cs` and find the class called `Native` near the top. It lists every Windows function the app calls directly. They are for finding the game window, the mouse, the keyboard, hotkeys, timing and how the window looks.
2. Search the code for `OpenProcess`, `ReadProcessMemory`, `WriteProcessMemory` or `CreateRemoteThread`. Programs normally need functions like these to read or change another program's memory. You won't find them in the code.
3. Open `Update.cs`. It is the only part that uses the internet.

## Build it yourself

If you don't want to trust the download, make your own copy:

1. Click **Code**, then **Download ZIP**, and unzip it.
2. Double-click `build.cmd`.
3. Open the `Coconet Free.exe` it makes.

It uses the compiler that comes with Windows, so there is nothing else to install. Your copy won't be byte-for-byte the same as the download, because the compiler puts a new time and ID in every build.

## Good to know

- Macros can be against a game's rules, and rules can change. Check the current rules first. You use Coconet at your own risk.
- Coconet Plus is a separate version that needs a code. You can ask for one on the [Discord](https://discord.gg/CJESbGhjYK). It adds auto totem, auto aquarium, hunt alerts and reports to Discord, and that code is not included here.
- The code is here to read and check. Please don't sell it or pass off changed copies as Coconet.
- Coconet is not made by, connected to or approved by Roblox or the makers of Fisch.

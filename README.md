# WakeMeUp for Windows

WakeMeUp is a portable Wake-on-LAN utility. Save up to 10 computers and send a wake packet from the list in one click. The app starts in English and also supports Simplified Chinese.

## Run

Download `WakeMeUp.exe` from the repository's Releases page and double-click it. The app uses the .NET Framework desktop runtime included with Windows 10 and 11.

1. Choose **Add computer**. Enter a name and the target network adapter's MAC address.
2. For a computer on the same network, start with **LAN broadcast** and UDP port **9**. For Internet mode, enter the destination hostname or IPv4 address and UDP port used by your network.
3. Save the computer, then choose **Wake** next to its name. The status shows whether Windows sent the packet. Check the target computer to confirm it woke up.

Enable Wake-on-LAN in the target computer's firmware and network adapter settings. Internet mode also depends on the routing configuration at the destination.

## Build

On 64-bit Windows, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` from the source directory. This builds `WakeMeUp.exe` using the Windows .NET Framework compiler.

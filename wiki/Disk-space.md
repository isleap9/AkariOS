# Disk space

**Optimize > Tools > Cleanup > Disk space** shows what fills a drive: its biggest folders and files, scanned in the background. It is **read only**: nothing is deleted from this page, and **Open** opens a folder or file's location in Explorer.

## Using it

1. Pick a drive. The system drive comes first; fixed and removable drives that are ready are listed.
2. Press **Scan**. The scan runs in its own runspace, so you can keep using AkariOS while it runs; **Stop** stops it and keeps what was read so far.
3. Read the status line: the drive, total size and file count, how long the scan took, and how many files it has seen. Folders Windows keeps to itself (for example System Volume Information) and reparse points are skipped. On a stopped scan it says "Stopped: what was read so far."
4. Two list panels show:
   - **Biggest folders** (25) — the largest folders directly under the drive, with everything inside them, each with its size, share bar and file count. **Open** opens the folder.
   - **Biggest files** (50) — the largest files anywhere on the drive, each with its size, share bar and folder. **Open** shows it in Explorer.

## Notes

- The scan reads metadata only; it doesn't modify or delete anything.
- Sizes are approximate and can change while Windows writes to the drive.
- To actually clean up, use the Cleanup Tweaks beside Disk space (for example **cleanup-temp-files**, **cleanup-windows-old**, **cleanup-event-logs**, **cleanup-old-drivers**) or Windows' Disk Cleanup. Those are Actions and ask before they run.
- Disk space sits under **Optimize > Tools > Cleanup** in both apps; the native app shows the same drive picker, status line and two lists.

## Related pages

- [Optimize & tweaks](Optimize)
- [Troubleshooting](Troubleshooting)

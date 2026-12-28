# The setting pages (ADR 0014, Akari-Tool's look; both apps since ADR 0017): each Category's Tweaks in titled sections,
# in the order they show. A Category not listed is one section with no title; a Category listed must name each of its
# Tweaks once (SettingGroupsTests, tests\Catalogue.Tests.ps1). Read by UI\CataloguePage.ps1 and the native
# Shell/SettingGroups. ASCII only.
@{
    Groups = @(
        # Optimize > Gaming performance
        @{ Page = 'Optimize/Gaming'; Name = 'Game Mode and scheduling'; Tweaks = @('gaming-game-mode', 'gaming-open-game-mode', 'gaming-hags', 'gaming-games-priority', 'gaming-gpu-priority', 'performance-system-responsiveness', 'win32-priority-separation', 'svchost-split-threshold') }
        @{ Page = 'Optimize/Gaming'; Name = 'Game Bar and recording'; Tweaks = @('disable-game-dvr', 'gaming-dvr-policy-off', 'gaming-capture-off', 'gaming-presence-writer-off', 'gaming-xbox-controller-no-game-bar', 'gaming-no-xbox-full-screen', 'gaming-game-bar-tips-off') }
        @{ Page = 'Optimize/Gaming'; Name = 'Display and graphics'; Tweaks = @('gaming-windowed-optimizations', 'gaming-vrr-optimizations-off', 'gaming-auto-hdr', 'gaming-auto-color-management', 'display-mpo-off', 'display-overlay-min-fps-off', 'display-fullscreen-exclusive', 'display-overlays-off', 'gaming-desktop-composition', 'gaming-wallpaper-compression', 'nvidia-legacy-sharpen') }
        @{ Page = 'Optimize/Gaming'; Name = 'Startup, background and storage'; Tweaks = @('performance-background-apps-off', 'performance-startup-delay-off', 'performance-open-startup-apps', 'performance-open-startup-taskmgr', 'performance-maintenance-off', 'performance-no-first-logon-animation', 'performance-timer-resolution', 'disable-memory-compression', 'performance-last-access-off', 'performance-write-cache-flushing-off', 'performance-defrag-schedule-off', 'performance-storage-sense-off', 'gaming-storage-sense-temporary-files', 'gaming-storage-sense-frequency', 'gaming-storage-sense-recycle-bin', 'gaming-storage-sense-downloads', 'gaming-search-whole-file-system', 'gaming-search-webview2', 'gaming-system-restore', 'performance-bitlocker-off', 'performance-icon-cache', 'performance-clean-temp') }
        @{ Page = 'Optimize/Gaming'; Name = 'Network'; Tweaks = @('network-dns', 'network-ipv6-preference', 'network-ipv4-only', 'network-no-throttling', 'network-no-nagle', 'network-block-razer-asus', 'network-no-ics-control') }
        @{ Page = 'Optimize/Gaming'; Name = 'Input and accessibility'; Tweaks = @('input-pointer-precision-off', 'input-mouse-hover-time', 'accessibility-shortcuts-off', 'accessibility-scrollbars-visible') }
        @{ Page = 'Optimize/Gaming'; Name = 'System and Explorer'; Tweaks = @('system-menu-show-delay', 'system-alt-tab', 'system-bsod-details', 'system-verbose-logon', 'update-no-app-archiving') }
        @{ Page = 'Optimize/Gaming'; Name = 'Security'; Tweaks = @('security-vbs-off', 'gaming-memory-integrity') }

        # Optimize > Visual effects: Performance Options' Visual Effects tab, the dropdown then one Toggle per checkbox
        @{ Page = 'Optimize/Visual effects'; Name = 'All at once'; Tweaks = @('performance-visual-effects') }
        @{ Page = 'Optimize/Visual effects'; Name = 'Animations'; Tweaks = @('visual-animate-controls-off', 'visual-minimize-animation-off', 'visual-taskbar-animations-off', 'visual-menu-animation-off', 'visual-tooltip-animation-off', 'visual-menu-fade-off', 'visual-combo-animation-off', 'visual-smooth-scroll-off') }
        @{ Page = 'Optimize/Visual effects'; Name = 'Shadows and transparency'; Tweaks = @('visual-cursor-shadow-off', 'visual-window-shadows-off', 'visual-selection-rectangle-off', 'visual-icon-shadows-off', 'visual-peek-off') }
        @{ Page = 'Optimize/Visual effects'; Name = 'Windows, thumbnails and text'; Tweaks = @('visual-drag-contents-off', 'visual-save-thumbnails', 'explorer-icons-only', 'visual-font-smoothing-off') }

        # Optimize > Power
        # Optimize > Power: AkariOS's own plan and switches
        # Optimize > Power: the plan tiles and the builder for the active plan
        @{ Page = 'Optimize/Power'; Name = 'Plan and mode'; Tweaks = @('power-ultimate-plan', 'power-mode-best-performance', 'power-throttling-off', 'power-video-on-battery') }
        @{ Page = 'Optimize/Power'; Name = 'Sleep and startup'; Tweaks = @('power-fast-startup-off', 'power-hibernate-off', 'power-s3-sleep', 'power-standby-no-network', 'power-no-sign-in-after-sleep', 'power-sleep-study-off', 'power-hide-lock-sleep', 'power-start-hibernate-menu') }
        @{ Page = 'Optimize/Power'; Name = 'Device power saving'; Tweaks = @('power-device-power-saving-off', 'power-network-adapter-power-saving-off') }
        @{ Page = 'Optimize/Power'; Name = 'Screen and sleep'; Tweaks = @('power-display-timeout', 'power-sleep-timeout', 'power-hibernate-timeout', 'power-disk-timeout', 'power-hybrid-sleep', 'power-wake-timers', 'power-desktop-slideshow') }
        @{ Page = 'Optimize/Power'; Name = 'Processor'; Tweaks = @('power-processor-min', 'power-processor-max', 'power-boost-mode', 'power-processor-epp', 'power-increase-policy', 'power-decrease-policy', 'power-increase-threshold', 'power-decrease-threshold', 'power-cooling-policy', 'power-core-parking-min', 'power-core-parking-max') }
        @{ Page = 'Optimize/Power'; Name = 'USB and PCIe'; Tweaks = @('power-usb-selective-suspend', 'power-pcie-link-state', 'power-usb-hub-timeout', 'power-usb3-link-pm') }
        @{ Page = 'Optimize/Power'; Name = 'Buttons and lid'; Tweaks = @('power-button-action', 'power-sleep-button-action', 'power-lid-action') }
        @{ Page = 'Optimize/Power'; Name = 'Battery'; Tweaks = @('power-low-battery-level', 'power-low-battery-action', 'power-low-battery-notification', 'power-critical-battery-level', 'power-critical-battery-action', 'power-critical-battery-notification', 'power-reserve-battery-level', 'power-energy-saver-level', 'power-energy-saver-brightness', 'power-energy-saver-policy') }
        @{ Page = 'Optimize/Power'; Name = 'Graphics and multimedia'; Tweaks = @('power-intel-graphics', 'power-amd-slider', 'power-ati-powerplay', 'power-switchable-graphics', 'power-sharing-media', 'power-video-quality-bias', 'power-video-playback', 'power-javascript-timer', 'power-wireless-mode') }

        # Optimize > Privacy
        @{ Page = 'Optimize/Privacy'; Name = 'Diagnostics and tracking'; Tweaks = @('privacy-telemetry', 'privacy-device-usage-off', 'privacy-inking-typing', 'privacy-no-document-history', 'privacy-powershell-telemetry', 'privacy-find-my-device', 'privacy-remote-assistance', 'privacy-online-speech-off') }
        @{ Page = 'Optimize/Privacy'; Name = 'Ads and suggestions'; Tweaks = @('privacy-ads', 'privacy-advertising-id-off', 'privacy-no-publishing-wizard') }
        @{ Page = 'Optimize/Privacy'; Name = 'Search'; Tweaks = @('privacy-web-search', 'privacy-search-highlights', 'privacy-cortana-off') }
        @{ Page = 'Optimize/Privacy'; Name = 'Copilot and AI'; Tweaks = @('privacy-copilot-ai', 'privacy-copilot-key-off', 'privacy-copilot-limits', 'privacy-copilot-runtime-off', 'privacy-copilot-microphone-deny', 'privacy-settings-agent-off', 'privacy-ai-agents-off') }
        @{ Page = 'Optimize/Privacy'; Name = 'Microsoft 365 Apps'; Tweaks = @('privacy-office-optional-experiences-off') }
        @{ Page = 'Optimize/Privacy'; Name = 'App permissions'; Tweaks = @('privacy-app-permissions', 'privacy-camera-deny', 'privacy-location', 'privacy-voice-activation', 'privacy-onedrive-no-folder-backup') }

        # Optimize > Update
        @{ Page = 'Optimize/Update'; Name = 'Windows Update'; Tweaks = @('update-mode', 'update-defer-policy', 'update-prevent-os-upgrade', 'update-latest-early', 'update-other-products', 'update-metered-downloads') }
        @{ Page = 'Optimize/Update'; Name = 'Restarts'; Tweaks = @('update-no-restart-signed-in', 'update-hide-shutdown-option', 'update-restart-notification', 'update-restart-asap', 'update-notification-level') }
        @{ Page = 'Optimize/Update'; Name = 'Drivers'; Tweaks = @('update-no-driver-updates', 'update-driver-coinstallers', 'update-block-logitech-assistant') }
        @{ Page = 'Optimize/Update'; Name = 'Store and other updates'; Tweaks = @('update-store-auto-update', 'update-maps-auto-update', 'update-delivery-optimization') }

        # Customize > Taskbar
        @{ Page = 'Customize/Taskbar'; Name = 'Layout'; Tweaks = @('taskbar-align-left', 'taskbar-position', 'taskbar-size', 'taskbar-lock-position-size', 'taskbar-multi-display', 'taskbar-unpin-all', 'taskbar-never-small-icons', 'taskbar-far-corner-desktop', 'taskbar-last-active-click', 'taskbar-end-task', 'taskbar-no-jump-list-hover', 'taskbar-no-share-window', 'taskbar-combine-buttons', 'taskbar-combine-other-displays', 'taskbar-other-displays-apps') }
        @{ Page = 'Customize/Taskbar'; Name = 'Buttons'; Tweaks = @('taskbar-hide-search', 'taskbar-hide-task-view', 'taskbar-disable-widgets', 'taskbar-disable-news-interests', 'taskbar-hide-chat', 'taskbar-hide-copilot', 'taskbar-hide-meet-now', 'taskbar-hide-resume', 'taskbar-no-recall-pin', 'taskbar-no-copilot-pwa-pin') }
        @{ Page = 'Customize/Taskbar'; Name = 'System tray'; Tweaks = @('taskbar-show-all-tray-icons', 'taskbar-hide-tray-arrow', 'taskbar-hide-security-icon', 'taskbar-battery-percentage', 'taskbar-simple-quick-settings', 'taskbar-quick-settings-unpin', 'taskbar-clock-seconds') }
        @{ Page = 'Customize/Taskbar'; Name = 'Behaviour'; Tweaks = @('taskbar-extended-hover-time', 'taskbar-no-badges', 'taskbar-no-flashing') }

        # Customize > Start
        @{ Page = 'Customize/Start'; Name = 'Layout'; Tweaks = @('start-new-menu', 'start-menu-size', 'start-all-apps-view', 'start-hide-pinned-section', 'start-hide-recent-section', 'start-hide-all-apps-section', 'start-hide-account-info', 'start-more-pins', 'start-hide-accessibility-folders') }
        @{ Page = 'Customize/Start'; Name = 'AkariOS'; Tweaks = @('start-akarios-pins', 'start-akarios-shortcuts') }
        @{ Page = 'Customize/Start'; Name = 'Recommended and suggestions'; Tweaks = @('start-hide-recommended', 'start-recommendations-policy', 'start-hide-recent-items', 'start-hide-recently-added', 'start-hide-most-used', 'start-hide-browsing-sites', 'start-hide-suggestions', 'start-hide-account-notifications', 'start-no-app-launch-tracking', 'start-shut-down-dialog-default') }

        # Customize > Explorer
        @{ Page = 'Customize/Explorer'; Name = 'Files and folders'; Tweaks = @('explorer-show-extensions', 'explorer-show-hidden-files', 'explorer-open-this-pc', 'explorer-drive-letters', 'explorer-no-new-tab', 'explorer-no-auto-folder-type', 'explorer-folder-options', 'explorer-hide-office-files', 'explorer-hide-frequent-folders', 'explorer-encrypted-compressed-color', 'explorer-typing-behavior', 'explorer-no-8dot3-names') }
        @{ Page = 'Customize/Explorer'; Name = 'Navigation pane'; Tweaks = @('explorer-hide-home', 'explorer-hide-gallery', 'explorer-hide-network', 'explorer-hide-music', 'explorer-hide-3d-objects', 'explorer-hide-removable-drives', 'explorer-nav-expand-current', 'explorer-nav-show-all-folders', 'explorer-nav-show-libraries', 'explorer-nav-recycle-bin') }
        @{ Page = 'Customize/Explorer'; Name = 'Look and menus'; Tweaks = @('explorer-windows10-ribbon', 'explorer-prelaunch') }
        @{ Page = 'Customize/Explorer'; Name = 'Views and selection'; Tweaks = @('explorer-compact-view', 'explorer-check-boxes', 'explorer-full-path-title', 'explorer-no-type-overlay', 'explorer-keep-thumbnail-cache', 'explorer-downloads-no-grouping') }
        @{ Page = 'Customize/Explorer'; Name = 'Behaviour'; Tweaks = @('explorer-separate-process', 'explorer-restore-folders', 'explorer-show-merge-conflicts', 'explorer-show-lnk-extension', 'explorer-show-protected-files', 'explorer-no-shortcut-suffix', 'explorer-detailed-transfer-dialog', 'explorer-no-store-open-with') }
        @{ Page = 'Customize/Explorer'; Name = 'Desktop and questions'; Tweaks = @('explorer-desktop-recycle-bin', 'explorer-desktop-this-pc', 'explorer-desktop-user-files', 'explorer-desktop-control-panel', 'explorer-desktop-network', 'explorer-recycle-bin-no-name', 'explorer-do-for-all-items', 'explorer-no-synced-delete-warning', 'explorer-no-uninstall-dialog') }
        @{ Page = 'Customize/Explorer'; Name = 'Windows and desktops'; Tweaks = @('explorer-open-apps-maximized', 'explorer-taskbar-all-desktops', 'explorer-alt-tab-all-desktops') }

        # Customize > Theme
        @{ Page = 'Customize/Theme'; Name = 'Colours'; Tweaks = @('theme-dark-mode', 'theme-black-accent', 'theme-no-transparency', 'theme-akarios-wallpaper', 'theme-black-wallpaper', 'theme-no-desktop-spotlight', 'theme-no-desktop-icon-changes') }
        @{ Page = 'Customize/Theme'; Name = 'Lock and sign-in screens'; Tweaks = @('theme-no-lock-screen', 'theme-black-lock-screen', 'theme-no-lock-screen-widgets', 'theme-no-sign-in-image', 'theme-no-signin-blur', 'theme-black-account-pictures') }

        # Customize > System
        @{ Page = 'Customize/System'; Name = 'Windows and menus'; Tweaks = @('system-snap', 'system-snap-off', 'system-100-percent-scaling', 'system-open-display-scaling', 'system-no-dynamic-lighting', 'system-settings-hide-home', 'system-aero-shake-off') }
        @{ Page = 'Customize/System'; Name = 'Start up and shut down'; Tweaks = @('system-fast-shutdown', 'system-no-boot-ui', 'system-password-sign-in', 'system-msconfig-no-restart-prompt', 'system-no-reopen-apps') }
        @{ Page = 'Customize/System'; Name = 'Consoles'; Tweaks = @('system-terminal-not-default', 'system-black-console', 'system-black-console-colors') }
        @{ Page = 'Customize/System'; Name = 'Clock and region'; Tweaks = @('system-time-server', 'system-utc-clock', 'system-open-date-time') }
        @{ Page = 'Customize/System'; Name = 'Fewer questions and extras'; Tweaks = @('system-no-autoplay', 'system-no-low-disk-warning', 'system-no-troubleshooters', 'system-no-share-suggestions', 'system-no-cross-device', 'system-no-windows-backup', 'system-no-web-services', 'system-default-printer', 'system-long-paths', 'system-no-wpbt', 'system-control-panel-icons', 'system-no-f1-help') }

        # Customize > Input
        @{ Page = 'Customize/Input'; Name = 'Mouse'; Tweaks = @('input-no-cursor-scheme', 'input-open-pointer-options') }
        @{ Page = 'Customize/Input'; Name = 'Keyboard and typing'; Tweaks = @('input-short-repeat-delay', 'input-numlock-on', 'input-typing', 'input-no-autocorrect', 'input-touch-keyboard', 'input-language-bar', 'input-clipboard-history', 'input-no-print-screen-snipping') }

        # Customize > Apps
        @{ Page = 'Customize/Apps'; Name = 'Browsers'; Tweaks = @('apps-edge-debloat', 'apps-edge-settings', 'apps-edge-ai-off', 'apps-edge-sidebar-off', 'apps-brave-debloat', 'apps-chrome-ai-off') }
        @{ Page = 'Customize/Apps'; Name = 'Built-in apps'; Tweaks = @('apps-store-settings', 'apps-store-no-search-ads', 'apps-notepad-settings', 'apps-notepad-no-new-badges', 'apps-photos-no-delete-warning', 'apps-terminal-no-close-tabs-warning', 'apps-classic-outlook', 'apps-app-actions-off') }

        # Hardware > Graphics
        @{ Page = 'Hardware/Graphics'; Name = 'Every graphics card'; Tweaks = @('graphics-msi-mode', 'graphics-p0-state', 'graphics-open-display') }
        @{ Page = 'Hardware/Graphics'; Name = 'NVIDIA'; Tweaks = @('graphics-nvidia-settings', 'graphics-hdcp-off', 'graphics-nvidia-rebar-force') }
        @{ Page = 'Hardware/Graphics'; Name = 'AMD and Intel'; Tweaks = @('graphics-amd-settings', 'graphics-amd-ulps-off', 'graphics-intel-settings') }

        # Advanced > Security
        @{ Page = 'Advanced/Security'; Name = 'Microsoft Defender'; Tweaks = @('security-defender-settings', 'security-defender-off', 'security-download-warning-off', 'security-firewall-off') }
        @{ Page = 'Advanced/Security'; Name = 'User Account Control'; Tweaks = @('security-uac-no-prompts', 'security-uac-off') }
        @{ Page = 'Advanced/Security'; Name = 'Processor and memory protections'; Tweaks = @('security-open-core-isolation', 'security-spectre-meltdown-off', 'security-dep-off', 'security-fault-tolerant-heap-off') }
        @{ Page = 'Advanced/Security'; Name = 'Encryption, drivers and Remote Desktop'; Tweaks = @('security-prevent-device-encryption', 'security-whql-secure-boot-bypass', 'security-rdp-unsigned-warning') }

        # Tools > Check
        @{ Page = 'Tools/Check'; Name = 'Hardware'; Tweaks = @('tools-bios-check', 'tools-storage-check', 'tools-ram-check', 'tools-gpu-check', 'tools-occt', 'tools-furmark') }
        @{ Page = 'Tools/Check'; Name = 'Input, display and network'; Tweaks = @('tools-mouse-polling-test', 'tools-controller-polling-test', 'tools-monitor-test', 'tools-bufferbloat-test') }
        @{ Page = 'Tools/Check'; Name = 'Windows'; Tweaks = @('tools-autoruns', 'tools-oosu10', 'tools-installed-programs', 'tools-optional-features', 'tools-windows-features') }

        # Tools > Drivers
        @{ Page = 'Tools/Drivers'; Name = 'Graphics drivers'; Tweaks = @('tools-driver-nvidia', 'tools-driver-nvidia-debloat', 'tools-driver-amd', 'tools-driver-amd-debloat', 'tools-driver-intel', 'tools-driver-intel-debloat') }
        @{ Page = 'Tools/Drivers'; Name = 'Clean and other drivers'; Tweaks = @('tools-ddu-clean', 'tools-ddu-manual', 'tools-controller-overclock') }
    )
}

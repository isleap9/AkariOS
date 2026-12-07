# Ported from Raphire's Win11Debloat (MIT) Regfiles/Disable_Chrome_AI_Features: Chrome's own group policies for its AI
# features (AIModeSettings and the rest, Win11Debloat's values). Missing is what Chrome decides.
@{
    Id          = 'apps-chrome-ai-off'
    Name        = 'Google Chrome: no AI features'
    Section     = 'Customize'
    Category    = 'Apps'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'For an installed Chrome, group policies switch its AI features off: AI mode, autofill predictions, tab and search suggestions, AI themes, DevTools AI, Gemini, help me write, history search, tab compare, third-party AI chat and voice typing.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'AIModeSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'AutofillPredictionSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'ChromeSuggestionsSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'CreateThemesSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'DevToolsGenAiSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'FindAndFillWithGeminiSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'GeminiSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'GeminiSparkSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'GenAILocalFoundationalModelSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'HelpMeWriteSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'HistorySearchSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'SearchContentSharingSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'SmartTabSharingSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'TabCompareSettings'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'ThirdPartyAiChatSettings'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Google\Chrome'; Name = 'VoiceTypingSettings'; Type = 'DWord'; Value = 2; Default = $null }
    )
}

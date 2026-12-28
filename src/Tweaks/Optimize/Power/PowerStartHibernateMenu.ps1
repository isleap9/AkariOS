# Hibernate in the Start menu power button menu.
@{
    Id          = 'power-start-hibernate-menu'
    Name        = 'Hibernate in the power menu'
    Section     = 'Optimize'
    Category    = 'Power'
    Risk        = 'Safe'
    Description = 'Shows the Hibernate option in the Start menu power button menu. Hibernation must also be enabled.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FlyoutMenuSettings'; Name = 'ShowHibernateOption'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
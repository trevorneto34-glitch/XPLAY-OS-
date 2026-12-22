<Page
    x:Class="XPLAY_OS.MainPage"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    Background="#101018">

    <Grid Padding="30">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <StackPanel Grid.Row="0" Margin="0,0,0,25">
            <TextBlock
                Text="XPLAY-OS"
                Foreground="#D8B45A"
                FontSize="36"
                FontWeight="Bold"/>

            <TextBlock
                Text="SUA CENTRAL DE JOGOS"
                Foreground="#AAAAAA"
                FontSize="14"/>
        </StackPanel>

        <Grid Grid.Row="1">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="220"/>
                <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>

            <StackPanel Grid.Column="0" Spacing="12">
                <Button Content="INÍCIO" Click="Home_Click"/>
                <Button Content="MEUS JOGOS" Click="Games_Click"/>
                <Button Content="BIBLIOTECA" Click="Library_Click"/>
                <Button Content="CONFIGURAÇÕES" Click="Settings_Click"/>
            </StackPanel>

            <Border
                Grid.Column="1"
                Background="#1B1B29"
                CornerRadius="18"
                Padding="30"
                Margin="20,0,0,0">

                <StackPanel VerticalAlignment="Center">
                    <TextBlock
                        Text="BEM-VINDO AO XPLAY-OS"
                        Foreground="White"
                        FontSize="28"
                        FontWeight="Bold"/>

                    <TextBlock
                        x:Name="StatusText"
                        Text="Sua central de jogos está pronta."
                        Foreground="#BBBBBB"
                        FontSize="18"
                        Margin="0,15,0,25"/>

                    <Button
                        Content="EXPLORAR JOGOS"
                        Width="220"
                        HorizontalAlignment="Left"
                        Click="Games_Click"/>
                </StackPanel>
            </Border>
        </Grid>

        <TextBlock
            Grid.Row="2"
            Text="CloudPlayX • XPLAY-OS 1.0"
            Foreground="#777777"
            HorizontalAlignment="Center"
            Margin="0,20,0,0"/>
    </Grid>
</Page>

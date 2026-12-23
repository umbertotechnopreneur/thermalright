/* VBWR B
 *
 * Project: Thermalright VibeWare
 * Repository: https://github.com/umbertotechnopreneur/thermalright
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * File: MainPage.CatalogRow.cs
 * Purpose: Supplies bindable appearance and selection state for theme library rows.
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Created with AI: OpenAI Codex; extracted existing first-party source; 2026-10-27.
 * Modified with AI: OpenAI Codex; source documentation and organization; 2026-10-27.
 * Human guidance: Umberto Giacobbi; maintainability and standard file headers.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 *
 * VBWR E */


using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace ThermalrightVibeWare.App;

public sealed partial class MainPage
{
    /// <summary>Stores one bindable category/theme row and its selection appearance.</summary>
    /// <param name="id">Stable category or theme identifier from the engine catalog.</param>
    /// <param name="name">Visible catalog label.</param>
    /// <param name="number">Optional formatted position in the theme list.</param>
    public sealed class CatalogRow(string id, string name, string number = "") : INotifyPropertyChanged
    {
        public string Id { get; } = id;
        public string Name { get; } = name;
        public string Number { get; } = number;
        public Brush Outline { get; private set; } = new SolidColorBrush(Colors.Transparent);
        public FontWeight Weight { get; private set; } = FontWeights.Normal;
        public Brush Ink { get; private set; } = MainPage.Brush("#F1F1FA");
        public Brush Accent { get; private set; } = MainPage.Brush("#7BC8DF");
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Updates selection emphasis and notifies the bound library row controls.</summary>
        /// <param name="light">Whether to use the light appearance.</param>
        /// <param name="selected">Whether this row is the currently selected library entry.</param>
        public void Update(bool light, bool selected)
        {
            Outline = selected ? MainPage.Brush(light ? "#276C89" : "#7BC8DF") : new SolidColorBrush(Colors.Transparent);
            Weight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            Ink = MainPage.Brush(selected ? light ? "#245F78" : "#A9E1EF" : light ? "#242231" : "#F1F1FA");
            Accent = MainPage.Brush(selected ? light ? "#276C89" : "#A9E1EF" : light ? "#737F90" : "#8794A8");
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
        }
    }
}

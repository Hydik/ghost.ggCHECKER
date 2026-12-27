// ghost.ggCHECKER — Окно выбора языка.

using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using GhostChecker.Localization;
using GhostChecker.Services;

namespace GhostChecker.Views;

/// <summary>
/// Окно выбора языка.
/// </summary>
public partial class LanguageWindow : Window
{

	public LanguageWindow()
	{
		InitializeComponent();
		UpdateTexts();
	}

	private void UpdateTexts()
	{
		base.Title = Strings.Get("Lang_WindowTitle");
		HeaderTitle.Text = Strings.Get("Lang_WindowTitle").ToUpperInvariant();
		HeaderSub.Text = Strings.Get("Lang_Subtitle");
		RuText.Text = Strings.Get("Lang_Russian");
		EnText.Text = Strings.Get("Lang_English");
		RuHint.Text = Strings.Get("Lang_RuHint");
		EnHint.Text = Strings.Get("Lang_EnHint");
		DoneText.Text = Strings.Get("Lang_Done");
		RuBtn.Tag = ((Strings.Current == "RU") ? "active" : null);
		EnBtn.Tag = ((Strings.Current == "EN") ? "active" : null);
	}

	private void Ru_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		Strings.SetLanguage("RU");
		UpdateTexts();
	}

	private void En_Click(object sender, RoutedEventArgs e)
	{
		SoundService.Click();
		Strings.SetLanguage("EN");
		UpdateTexts();
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState == MouseButtonState.Pressed)
		{
			try
			{
				DragMove();
			}
			catch
			{
			}
		}
	}

}

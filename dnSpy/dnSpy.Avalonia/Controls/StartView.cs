/*
    Copyright (C) 2014-2019 de4dot@gmail.com

    This file is part of dnSpy

    dnSpy is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    dnSpy is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with dnSpy.  If not, see <http://www.gnu.org/licenses/>.
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace dnSpy.Avalonia.Controls {
	// Shown instead of the code in tabs that don't show anything
	sealed class StartView : Border {
		const int MaxFiles = 8;

		readonly TextBlock title;
		readonly TextBlock description;
		readonly StackPanel recentFiles;

		public event EventHandler? OpenClicked;
		public event EventHandler? OpenRuntimeAssemblyClicked;
		public event EventHandler<string>? RecentFileClicked;

		public StartView() {
			this.Bind(BackgroundProperty, this.GetResourceObservable("WellBrush"));
			title = new TextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold };
			description = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 16) };
			description.Bind(TextBlock.ForegroundProperty, description.GetResourceObservable("MutedBrush"));
			var open = new Button { Content = "Open file...", Classes = { "accent" } };
			open.Click += (s, e) => OpenClicked?.Invoke(this, EventArgs.Empty);
			var openRuntime = new Button { Content = "Open .NET assembly..." };
			openRuntime.Click += (s, e) => OpenRuntimeAssemblyClicked?.Invoke(this, EventArgs.Empty);
			recentFiles = new StackPanel { Margin = new Thickness(0, 28, 0, 0) };
			Child = new ScrollViewer {
				Content = new StackPanel {
					Margin = new Thickness(48, 56, 48, 24),
					MaxWidth = 620,
					HorizontalAlignment = HorizontalAlignment.Left,
					Children = {
						title,
						description,
						new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { open, openRuntime } },
						recentFiles,
					},
				},
			};
		}

		public void Update(bool hasDocuments, IEnumerable<string> filenames) {
			title.Text = hasDocuments ? "Nothing selected" : "Open an assembly";
			description.Text = hasDocuments ?
				"Select a type or member in the tree to see its code, or open another file." :
				"Drop .dll and .exe files on this window, or open them from here.";

			recentFiles.Children.Clear();
			var files = filenames.Take(MaxFiles).ToArray();
			if (files.Length == 0)
				return;
			recentFiles.Children.Add(new TextBlock { Text = "Recent files", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
			foreach (var filename in files) {
				var directory = new TextBlock { Text = Path.GetDirectoryName(filename), TextTrimming = TextTrimming.PathSegmentEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
				directory.Bind(TextBlock.ForegroundProperty, directory.GetResourceObservable("MutedBrush"));
				var name = new TextBlock { Text = Path.GetFileName(filename), VerticalAlignment = VerticalAlignment.Center };
				DockPanel.SetDock(name, Dock.Left);
				var button = new Button {
					Classes = { "flat" },
					Content = new DockPanel { Children = { name, directory } },
					HorizontalAlignment = HorizontalAlignment.Stretch,
					// The text is aligned with the title
					Margin = new Thickness(-6, 0, 0, 0),
				};
				ToolTip.SetTip(button, filename);
				button.Click += (s, e) => RecentFileClicked?.Invoke(this, filename);
				recentFiles.Children.Add(button);
			}
		}
	}
}

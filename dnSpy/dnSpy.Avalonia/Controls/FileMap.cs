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
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using dnSpy.Avalonia.Hex;

namespace dnSpy.Avalonia.Controls {
	// A map of the module's file, from the first byte to the last one. The bytes of the current member are marked.
	// Clicking it raises an event with the clicked bytes.
	sealed class FileMap : Control {
		const double MinMarkWidth = 3;
		const double LabelFontSize = 11;

		public static readonly StyledProperty<IBrush?> CodeBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(CodeBrush));
		public static readonly StyledProperty<IBrush?> MetadataBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(MetadataBrush));
		public static readonly StyledProperty<IBrush?> ResourcesBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(ResourcesBrush));
		public static readonly StyledProperty<IBrush?> OtherBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(OtherBrush));
		public static readonly StyledProperty<IBrush?> MarkBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(MarkBrush));
		public static readonly StyledProperty<IBrush?> TextBrushProperty = AvaloniaProperty.Register<FileMap, IBrush?>(nameof(TextBrush));

		public IBrush? CodeBrush { get => GetValue(CodeBrushProperty); set => SetValue(CodeBrushProperty, value); }
		public IBrush? MetadataBrush { get => GetValue(MetadataBrushProperty); set => SetValue(MetadataBrushProperty, value); }
		public IBrush? ResourcesBrush { get => GetValue(ResourcesBrushProperty); set => SetValue(ResourcesBrushProperty, value); }
		public IBrush? OtherBrush { get => GetValue(OtherBrushProperty); set => SetValue(OtherBrushProperty, value); }
		public IBrush? MarkBrush { get => GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }
		public IBrush? TextBrush { get => GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }

		public FileLayout? Layout { get; private set; }
		public IReadOnlyList<(long offset, long length)> Marks { get; private set; } = Array.Empty<(long offset, long length)>();

		public event Action<FileLayout, long, long>? RangeClicked;

		static FileMap() => AffectsRender<FileMap>(CodeBrushProperty, MetadataBrushProperty, ResourcesBrushProperty, OtherBrushProperty, MarkBrushProperty, TextBrushProperty);

		public FileMap() => Cursor = new Cursor(StandardCursorType.Hand);

		public void Update(FileLayout? layout, IReadOnlyList<(long offset, long length)> marks) {
			Layout = layout;
			Marks = marks;
			IsVisible = layout is not null;
			ToolTip.SetTip(this, null);
			InvalidateVisual();
		}

		double ToX(long offset) => Layout is null ? 0 : (double)offset / Layout.Length * Bounds.Width;

		(double x, double width) GetMarkPosition((long offset, long length) mark) {
			double width = Math.Max(MinMarkWidth, ToX(mark.length));
			return (Math.Clamp(ToX(mark.offset), 0, Math.Max(0, Bounds.Width - width)), width);
		}

		public override void Render(DrawingContext context) {
			if (Layout is null)
				return;
			double height = Bounds.Height;
			foreach (var region in Layout.Regions) {
				double x = ToX(region.Start);
				// There's a gap between the regions but small regions are still visible
				double width = Math.Max(1, ToX(region.End) - x - 1);
				context.FillRectangle(GetBrush(region.Kind), new Rect(x, 0, width, height));
			}

			// Marks that are next to each other are drawn as one, there can be thousands of them
			if (MarkBrush is IBrush markBrush) {
				double start = -1, end = -1;
				foreach (var mark in Marks) {
					var (x, width) = GetMarkPosition(mark);
					if (start >= 0 && x <= end) {
						end = Math.Max(end, x + width);
						continue;
					}
					if (start >= 0)
						context.FillRectangle(markBrush, new Rect(start, 0, end - start, height));
					start = x;
					end = x + width;
				}
				if (start >= 0)
					context.FillRectangle(markBrush, new Rect(start, 0, end - start, height));
			}

			var typeface = new Typeface(GetValue(TextBlock.FontFamilyProperty));
			foreach (var region in Layout.Regions) {
				var text = new FormattedText(region.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, LabelFontSize, TextBrush);
				double start = ToX(region.Start) + 5;
				double end = ToX(region.End) - 6 - text.Width;
				if (start > end)
					continue;
				// It's not shown if there's no room for it next to the marks
				double x = !HasMark(start, text.Width) ? start : !HasMark(end, text.Width) ? end : double.NaN;
				if (!double.IsNaN(x))
					context.DrawText(text, new Point(x, (height - text.Height) / 2));
			}
		}

		bool HasMark(double x, double width) {
			foreach (var mark in Marks) {
				var (markX, markWidth) = GetMarkPosition(mark);
				if (markX < x + width + 2 && x - 2 < markX + markWidth)
					return true;
			}
			return false;
		}

		IBrush GetBrush(FileRegionKind kind) => kind switch {
			FileRegionKind.Code => CodeBrush,
			FileRegionKind.Metadata => MetadataBrush,
			FileRegionKind.Resources => ResourcesBrush,
			_ => OtherBrush,
		} ?? Brushes.Gray;

		(long offset, long length)? GetMark(double x) {
			foreach (var mark in Marks) {
				var (markX, width) = GetMarkPosition(mark);
				if (markX - 2 <= x && x <= markX + width + 2)
					return mark;
			}
			return null;
		}

		long ToOffset(double x) => Layout is null || Bounds.Width <= 0 ? 0 : Math.Clamp((long)(x / Bounds.Width * Layout.Length), 0, Layout.Length - 1);

		protected override void OnPointerMoved(PointerEventArgs e) {
			base.OnPointerMoved(e);
			if (Layout is null)
				return;
			double x = e.GetPosition(this).X;
			string text;
			if (GetMark(x) is { } mark)
				text = $"Shown now: 0x{mark.offset:X8}, {mark.length:N0} bytes";
			else if (Layout.FindRegion(ToOffset(x)) is { } region)
				text = $"{region.Name}: 0x{region.Start:X8} to 0x{region.End - 1:X8}, {region.End - region.Start:N0} bytes";
			else
				return;
			ToolTip.SetTip(this, text + Environment.NewLine + "Click to show these bytes in the hex editor");
		}

		protected override void OnPointerPressed(PointerPressedEventArgs e) {
			base.OnPointerPressed(e);
			if (Layout is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
				return;
			double x = e.GetPosition(this).X;
			var (offset, length) = GetMark(x) ?? (ToOffset(x), 1);
			RangeClicked?.Invoke(Layout, offset, length);
			e.Handled = true;
		}
	}
}

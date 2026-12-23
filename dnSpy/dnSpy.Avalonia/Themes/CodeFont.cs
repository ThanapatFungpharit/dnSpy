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

using Avalonia.Media;

namespace dnSpy.Avalonia.Themes {
	// The font used by the code viewers and editors, the hex editor and the output windows
	static class CodeFont {
		// The other fonts have the characters that the first one doesn't have
		public const string DefaultFamilyName = "avares://dnSpy.Avalonia/Fonts#Atkinson Hyperlegible Mono, Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace";

		// Multiplied by the font's own line height, which is already tall
		public const double LineHeightFactor = 1;

		public static FontFamily Default { get; } = new FontFamily(DefaultFamilyName);

		// The name is empty if the user hasn't picked a font
		public static FontFamily Create(string name) => name.Length == 0 ? Default : new FontFamily(name + ", " + DefaultFamilyName);
	}
}

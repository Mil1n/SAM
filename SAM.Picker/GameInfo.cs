/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Globalization;

namespace SAM.Picker
{
    internal sealed class GameInfo
    {
        public uint Id { get; }
        public string Type { get; set; }
        public OfferKind Offer { get; set; }
        public bool HasCards { get; set; }
        public bool Installed { get; set; }
        public bool Favorite { get; set; }
        public string ImageUrl { get; set; }
        public string Name { get; set; }
        public string AppId => Id.ToString(CultureInfo.InvariantCulture);

        public GameInfo(uint id, string type)
        {
            Id = id;
            Type = type;
            Name = "App " + AppId;
        }

        public bool Matches(string query) => Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
            AppId.StartsWith(query, StringComparison.Ordinal);
    }
}

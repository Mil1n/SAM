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

using System.Globalization;
using static SAM.Shared.Preferences;

namespace SAM.Game.Stats
{
    internal sealed class IntStatInfo : StatInfo
    {
        private readonly IntegerStatDefinition _rules;
        private readonly int _original;
        private int _value;
        public override string Original => _original.ToString(CultureInfo.CurrentCulture);
        public override string Value => _value.ToString(CultureInfo.CurrentCulture);
        public override bool IsModified => _value != _original;

        public IntStatInfo(IntegerStatDefinition definition, int value) : base(definition)
        {
            _rules = definition;
            _original = _value = value;
        }

        public override string TryEdit(string text)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var value))
                return L("Enter an integer", "Введите целое число");
            var error = Validate(value, _original, _rules.MinValue, _rules.MaxValue, _rules.MaxChange);
            if (error == null) _value = value;
            return error;
        }

        public override void Discard() => _value = _original;
        public override bool Apply(API.IUserStats client) => !IsProtected && client.SetStatValue(Id, _value);
    }
}

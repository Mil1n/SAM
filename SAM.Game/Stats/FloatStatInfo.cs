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
    internal sealed class FloatStatInfo : StatInfo
    {
        private readonly FloatStatDefinition _rules;
        private readonly float _original;
        private float _value;
        public override string Original => _original.ToString("R", CultureInfo.CurrentCulture);
        public override string Value => _value.ToString("R", CultureInfo.CurrentCulture);
        public override bool IsModified => !_value.Equals(_original);

        public FloatStatInfo(FloatStatDefinition definition, float value) : base(definition)
        {
            _rules = definition;
            _original = _value = value;
        }

        public override string TryEdit(string text)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value))
                return L("Enter a number", "Введите число");
            var error = Validate(value, _original, _rules.MinValue, _rules.MaxValue, _rules.MaxChange);
            if (error == null) _value = value;
            return error;
        }

        public override void Discard() => _value = _original;
        public override bool Apply(API.IUserStats client) => !IsProtected && client.SetStatValue(Id, _value);
    }
}

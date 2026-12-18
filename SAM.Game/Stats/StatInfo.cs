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
using static SAM.Shared.Preferences;

namespace SAM.Game.Stats
{
    internal abstract class StatInfo
    {
        public StatDefinition Definition { get; }
        public string Id => Definition.Id;
        public string DisplayName => Definition.DisplayName ?? Id;
        public bool IsProtected => Definition.IsProtected;
        public abstract string Original { get; }
        public abstract string Value { get; }
        public abstract bool IsModified { get; }
        public abstract string TryEdit(string text);
        public abstract void Discard();
        public abstract bool Apply(API.IUserStats client);

        protected StatInfo(StatDefinition definition) => Definition = definition;

        protected string Validate(double value, double original, double min, double max, double change)
        {
            if (value == original) return null;
            if (IsProtected) return L("Protected statistic", "Защищённая статистика");
            if (double.IsNaN(value) || double.IsInfinity(value)) return L("Enter a finite number", "Введите конечное число");
            if (value < min || value > max) return L($"Allowed range {min} … {max}", $"Допустимый диапазон {min} … {max}");
            if (Definition.IncrementOnly && value < original) return L("Can only increase", "Можно только увеличивать");
            if (change > 0 && Math.Abs(value - original) > change)
                return L($"Maximum change ±{change}", $"Максимальное изменение ±{change}");
            return null;
        }
    }
}

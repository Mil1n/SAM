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

namespace SAM.Game.Stats
{
    internal sealed class AchievementInfo
    {
        public AchievementDefinition Definition { get; }
        public string Id => Definition.Id;
        public string Name => string.IsNullOrEmpty(Definition.Name) || Definition.Name.StartsWith("#", StringComparison.Ordinal)
            ? Id : Definition.Name;
        public string Description => Definition.Description ?? "";
        public bool IsProtected => (Definition.Permission & 3) != 0;
        public bool IsAchieved { get; }
        public bool Selected { get; private set; }
        public bool IsModified => IsAchieved != Selected;
        public DateTime? UnlockTime { get; }
        public string Icon => IsAchieved || string.IsNullOrEmpty(Definition.IconLocked)
            ? Definition.IconNormal : Definition.IconLocked;

        public AchievementInfo(AchievementDefinition definition, bool achieved, uint unlockTime)
        {
            Definition = definition;
            IsAchieved = Selected = achieved;
            if (achieved && unlockTime > 0) UnlockTime = DateTimeOffset.FromUnixTimeSeconds(unlockTime).LocalDateTime;
        }

        public void Set(bool value)
        {
            if (!IsProtected) Selected = value;
        }
    }
}

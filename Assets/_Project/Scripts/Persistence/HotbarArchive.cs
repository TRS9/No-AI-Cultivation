using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Persistence
{
    internal sealed class HotbarArchive : ISaveable
    {
        private readonly SaveService owner;
        public HotbarArchive(SaveService owner) => this.owner = owner;
        public string SaveKey => "hotbar";
        public int Order => 15;
        public object Capture()
        {
            var data = new SaveData();
            Write(data);
            return data.hotbarMachineIds;
        }
        public void Restore(object snapshot) => Read(new SaveData { hotbarMachineIds = (List<string>)snapshot });
        public void Write(SaveData data)
        {
            var source = Services.Get<HotbarDataSource>();
            if (source == null) return;

            data.hotbarMachineIds = new List<string>(source.SlotCount);
            for (int i = 0; i < source.SlotCount; i++)
                {
                var slot = source.GetSlot(i);
                data.hotbarMachineIds.Add(slot != null ? slot.MachineId : null);
            }
        }

        public void Read(SaveData data)
        {
            // Old saves have no hotbar field. Leave the catalogue defaults intact in that case.
            if (data?.hotbarMachineIds == null) return;
            var source = Services.Get<HotbarDataSource>();
            if (source == null) return;

            for (int i = 0; i < source.SlotCount; i++)
            {
                string id = i < data.hotbarMachineIds.Count ? data.hotbarMachineIds[i] : null;
                var machine = string.IsNullOrEmpty(id)
                    ? null
                    : owner.allMachines?.Find(m => m != null && m.MatchesSaveId(id));
                if (machine == null) source.ClearSlot(i);
                else source.SetSlot(i, machine);
            }
        }

        public static void Clear()
        {
            var source = Services.Get<HotbarDataSource>();
            if (source != null) source.ClearAll();
        }

    }
}

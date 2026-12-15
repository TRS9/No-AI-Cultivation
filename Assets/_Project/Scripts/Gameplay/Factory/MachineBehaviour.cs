using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    [DisallowMultipleComponent, RequireComponent(typeof(MachineGuid))]
    public sealed class MachineBehaviour : MonoBehaviour
    {
        public static GameObject Spawn(MachineData data, Vector3 position, Quaternion rotation, string guid = null)
        {
            if (!data || !data.prefab || !data.prefab.GetComponent<MachineBehaviour>() ||
                data.prefab.GetComponent<IMachineDataReceiver>() == null)
            {
                Debug.LogError($"Missing machine behaviour for {data}.");
                return null;
            }
            var instance = Instantiate(data.prefab, position, rotation);
            instance.name = data.machineName;
            instance.SetActive(true);
            instance.GetComponent<IMachineDataReceiver>().SetMachineData(data);
            var identity = instance.GetComponent<MachineGuid>();
            if (string.IsNullOrEmpty(guid)) identity.AssignNewGuid();
            else identity.SetGuid(guid);
            return instance;
        }
    }
}

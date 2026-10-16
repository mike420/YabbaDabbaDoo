using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>One of the car's two seats (the bundle's SitPoints): E on it sits there. The car does the rest.</summary>
    internal class CarSeat : MonoBehaviour, Hoverable, Interactable
    {
        public FlintstoneCar m_car;
        public int m_seat;

        public string GetHoverName() => m_car != null ? m_car.GetHoverName() : "";

        public string GetHoverText() => m_car != null ? m_car.SeatHoverText(m_seat) : "";

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            return m_car != null && m_car.InteractSeat(user, hold, m_seat, alt);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => m_car != null && m_car.UseItem(user, item);

        public float GetHoverOffset() => 0f;
    }
}

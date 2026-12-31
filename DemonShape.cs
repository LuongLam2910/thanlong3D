namespace DesktopDragon3D
{
    // =========================================================================
    // HOW BROAD AND DEEP QUỶ VƯƠNG IS, measured in his drawings from in front and from the side: half widths from the neck to the hips,
    // from the shoulder to the wrist, from the hip to the ankle, the height of his shoe from heel to toes. In the pixels of WukongRig.
    // =========================================================================
    internal sealed class DemonShape
    {
        public float[] TorsoWide, TorsoDeep, TorsoAhead, ArmWide, ArmDeep, LegWide, LegDeep, LegAhead, FootHigh, FootLong;
        public float FlowAcross, WeaponAcross;          // width by height of what flows and of the dagger

        public static readonly DemonShape[] Stars = new DemonShape[]
        {
            new DemonShape   // 1 star
            {
                TorsoWide = new float[] { 22.7f, 32.9f, 37.3f, 37.9f, 37.9f, 37.9f, 37.9f, 36.8f, 34.5f, 33.5f, 34.2f, 35.3f, 36.5f, 37.3f, 38.4f, 39.1f, 38.8f, 38.6f, 38.9f },
                TorsoDeep = new float[] { 13.2f, 17.4f, 20.9f, 23.7f, 24.7f, 23.3f, 21.9f, 21.3f, 21.0f, 21.5f, 22.3f, 23.1f, 23.8f, 24.3f, 24.6f, 24.3f, 22.9f, 21.3f, 20.1f },
                TorsoAhead = new float[] { 0.0f, 0.8f, 2.1f, 3.8f, 5.0f, 5.2f, 5.2f, 5.4f, 5.7f, 5.5f, 5.0f, 4.2f, 3.3f, 2.5f, 1.7f, 0.9f, 0.4f, 0.3f, 0.5f },
                ArmWide = new float[] { 12.0f, 11.4f, 10.9f, 10.8f, 11.2f, 10.9f, 9.3f, 8.1f, 7.9f, 7.4f, 6.4f, 5.4f, 4.8f, 4.8f, 5.1f },
                ArmDeep = new float[] { 21.0f, 19.3f, 15.5f, 12.7f, 12.9f, 13.5f, 11.5f, 9.5f, 9.3f, 9.6f, 9.2f, 8.0f, 6.8f, 6.3f, 6.2f },
                LegWide = new float[] { 19.6f, 19.1f, 18.7f, 18.0f, 16.9f, 15.6f, 14.7f, 14.6f, 14.7f, 14.7f, 14.4f, 14.1f, 13.8f, 13.0f, 12.0f },
                LegDeep = new float[] { 24.9f, 22.0f, 20.0f, 18.9f, 17.9f, 17.1f, 16.6f, 16.2f, 15.7f, 15.0f, 14.5f, 14.2f, 14.8f, 14.3f, 10.3f },
                LegAhead = new float[] { 0.0f, 0.5f, 1.3f, 1.6f, 1.6f, 1.5f, 1.0f, 0.0f, -1.0f, -1.4f, -1.2f, 0.0f, 1.7f, 1.9f, 0.0f },
                FootHigh = new float[] { 24.9f, 24.9f, 24.9f, 24.9f, 24.9f, 24.0f, 21.4f, 17.8f, 14.8f, 12.3f, 9.3f },
                FootLong = new float[] { 55.4f },
            },
            new DemonShape   // 2 star
            {
                TorsoWide = new float[] { 31.1f, 35.0f, 37.3f, 37.9f, 37.9f, 37.4f, 36.3f, 35.8f, 36.2f, 37.6f, 39.0f, 40.2f, 40.9f, 39.9f, 38.7f, 39.0f, 40.0f, 40.9f, 41.7f },
                TorsoDeep = new float[] { 21.2f, 23.9f, 26.4f, 27.5f, 27.3f, 26.8f, 25.9f, 24.7f, 24.0f, 24.0f, 24.9f, 26.2f, 26.1f, 24.8f, 23.6f, 22.8f, 22.1f, 21.6f, 21.3f },
                TorsoAhead = new float[] { 0.0f, 1.5f, 3.4f, 6.2f, 8.9f, 10.4f, 10.7f, 10.6f, 10.0f, 8.8f, 7.1f, 5.2f, 4.0f, 3.1f, 2.3f, 1.3f, 0.4f, -0.2f, -0.6f },
                ArmWide = new float[] { 13.2f, 12.5f, 12.1f, 12.0f, 11.9f, 11.6f, 10.9f, 10.0f, 8.9f, 7.7f, 6.5f, 5.7f, 5.5f, 6.0f, 6.7f },
                ArmDeep = new float[] { 21.0f, 21.0f, 19.4f, 15.5f, 13.6f, 14.7f, 15.4f, 15.4f, 14.7f, 13.5f, 12.5f, 11.6f, 10.3f, 9.1f, 8.2f },
                LegWide = new float[] { 19.0f, 19.4f, 19.6f, 18.5f, 16.4f, 15.2f, 15.3f, 15.1f, 14.8f, 14.7f, 14.6f, 13.7f, 11.4f, 10.0f, 10.7f },
                LegDeep = new float[] { 23.0f, 22.1f, 21.3f, 20.2f, 18.8f, 17.6f, 16.7f, 16.0f, 15.7f, 15.7f, 15.4f, 14.4f, 13.0f, 11.8f, 10.3f },
                LegAhead = new float[] { 0.0f, 0.1f, 0.3f, 0.6f, 0.8f, 0.7f, 0.2f, -1.1f, -2.5f, -2.8f, -1.8f, -0.9f, 0.2f, 1.1f, 0.0f },
                FootHigh = new float[] { 14.6f, 21.8f, 24.3f, 24.3f, 24.3f, 24.0f, 22.5f, 19.2f, 16.1f, 12.8f, 7.2f },
                FootLong = new float[] { 58.8f },
                WeaponAcross = 0.167f,
            },
            new DemonShape   // 3 stars are not drawn: like 4
            {
                TorsoWide = new float[] { 29.4f, 34.6f, 37.3f, 37.9f, 37.9f, 37.9f, 37.3f, 36.3f, 35.7f, 36.2f, 37.3f, 37.6f, 37.0f, 37.6f, 39.2f, 40.3f, 41.0f, 41.3f, 41.2f },
                TorsoDeep = new float[] { 14.5f, 19.2f, 23.4f, 26.8f, 28.3f, 27.6f, 26.0f, 24.5f, 23.4f, 23.3f, 24.5f, 25.5f, 25.0f, 24.3f, 24.3f, 23.9f, 22.4f, 21.2f, 20.5f },
                TorsoAhead = new float[] { 0.0f, 0.0f, 0.4f, 1.5f, 2.7f, 3.5f, 4.2f, 5.0f, 5.2f, 4.8f, 4.0f, 3.3f, 2.7f, 2.3f, 1.4f, 0.5f, 0.1f, 0.0f, -0.2f },
                ArmWide = new float[] { 16.3f, 15.3f, 14.2f, 12.9f, 11.7f, 11.1f, 11.0f, 11.2f, 11.0f, 10.5f, 10.0f, 9.8f, 9.7f, 8.5f, 5.8f },
                ArmDeep = new float[] { 21.0f, 21.0f, 20.3f, 16.9f, 13.1f, 12.6f, 13.1f, 13.1f, 12.9f, 12.7f, 12.4f, 11.9f, 11.4f, 11.1f, 10.9f },
                LegWide = new float[] { 19.7f, 19.1f, 17.8f, 16.1f, 14.3f, 13.2f, 13.1f, 13.7f, 14.0f, 13.5f, 12.2f, 11.3f, 10.9f, 10.4f, 10.0f },
                LegDeep = new float[] { 24.3f, 22.0f, 20.5f, 19.1f, 17.3f, 15.8f, 15.2f, 15.2f, 15.3f, 14.9f, 14.2f, 13.6f, 13.3f, 12.5f, 10.3f },
                LegAhead = new float[] { 0.0f, 1.3f, 1.8f, 1.9f, 2.0f, 2.1f, 1.4f, -0.1f, -1.6f, -2.0f, -1.5f, -0.7f, 0.2f, 0.8f, 0.0f },
                FootHigh = new float[] { 21.5f, 24.3f, 25.2f, 25.2f, 24.8f, 22.6f, 18.7f, 15.8f, 14.7f, 13.0f, 8.7f },
                FootLong = new float[] { 65.9f },
                FlowAcross = 0.90f,
                WeaponAcross = 0.210f,
            },
            new DemonShape   // 4 star
            {
                TorsoWide = new float[] { 29.4f, 34.6f, 37.3f, 37.9f, 37.9f, 37.9f, 37.3f, 36.3f, 35.7f, 36.2f, 37.3f, 37.6f, 37.0f, 37.6f, 39.2f, 40.3f, 41.0f, 41.3f, 41.2f },
                TorsoDeep = new float[] { 14.5f, 19.2f, 23.4f, 26.8f, 28.3f, 27.6f, 26.0f, 24.5f, 23.4f, 23.3f, 24.5f, 25.5f, 25.0f, 24.3f, 24.3f, 23.9f, 22.4f, 21.2f, 20.5f },
                TorsoAhead = new float[] { 0.0f, 0.0f, 0.4f, 1.5f, 2.7f, 3.5f, 4.2f, 5.0f, 5.2f, 4.8f, 4.0f, 3.3f, 2.7f, 2.3f, 1.4f, 0.5f, 0.1f, 0.0f, -0.2f },
                ArmWide = new float[] { 16.3f, 15.3f, 14.2f, 12.9f, 11.7f, 11.1f, 11.0f, 11.2f, 11.0f, 10.5f, 10.0f, 9.8f, 9.7f, 8.5f, 5.8f },
                ArmDeep = new float[] { 21.0f, 21.0f, 20.3f, 16.9f, 13.1f, 12.6f, 13.1f, 13.1f, 12.9f, 12.7f, 12.4f, 11.9f, 11.4f, 11.1f, 10.9f },
                LegWide = new float[] { 19.7f, 19.1f, 17.8f, 16.1f, 14.3f, 13.2f, 13.1f, 13.7f, 14.0f, 13.5f, 12.2f, 11.3f, 10.9f, 10.4f, 10.0f },
                LegDeep = new float[] { 24.3f, 22.0f, 20.5f, 19.1f, 17.3f, 15.8f, 15.2f, 15.2f, 15.3f, 14.9f, 14.2f, 13.6f, 13.3f, 12.5f, 10.3f },
                LegAhead = new float[] { 0.0f, 1.3f, 1.8f, 1.9f, 2.0f, 2.1f, 1.4f, -0.1f, -1.6f, -2.0f, -1.5f, -0.7f, 0.2f, 0.8f, 0.0f },
                FootHigh = new float[] { 21.5f, 24.3f, 25.2f, 25.2f, 24.8f, 22.6f, 18.7f, 15.8f, 14.7f, 13.0f, 8.7f },
                FootLong = new float[] { 65.9f },
                FlowAcross = 0.90f,
                WeaponAcross = 0.210f,
            },
            new DemonShape   // 5 star
            {
                TorsoWide = new float[] { 25.5f, 33.6f, 37.3f, 37.9f, 37.9f, 36.9f, 33.4f, 29.0f, 28.2f, 30.9f, 33.5f, 36.0f, 37.2f, 37.3f, 38.3f, 39.3f, 40.0f, 40.3f, 40.1f },
                TorsoDeep = new float[] { 15.1f, 19.9f, 23.9f, 26.8f, 28.3f, 27.8f, 25.7f, 22.7f, 20.7f, 20.9f, 23.1f, 25.2f, 25.6f, 25.0f, 23.5f, 21.7f, 20.6f, 20.0f, 19.4f },
                TorsoAhead = new float[] { 0.0f, -0.1f, 0.4f, 2.0f, 4.3f, 6.7f, 8.5f, 9.4f, 9.3f, 8.3f, 6.7f, 4.7f, 2.7f, 1.3f, 0.8f, 0.5f, 0.1f, -0.4f, -0.8f },
                ArmWide = new float[] { 14.5f, 13.9f, 13.0f, 12.0f, 10.8f, 10.0f, 10.5f, 12.0f, 12.9f, 12.1f, 10.1f, 8.1f, 7.2f, 7.4f, 8.1f },
                ArmDeep = new float[] { 21.0f, 20.4f, 17.3f, 12.9f, 11.2f, 11.1f, 10.6f, 10.9f, 12.2f, 13.2f, 12.8f, 11.4f, 9.9f, 8.4f, 7.3f },
                LegWide = new float[] { 19.3f, 18.6f, 17.0f, 15.1f, 14.3f, 14.2f, 13.9f, 14.0f, 14.6f, 13.6f, 10.7f, 9.3f, 9.7f, 10.0f, 10.1f },
                LegDeep = new float[] { 21.5f, 20.3f, 18.8f, 16.9f, 15.3f, 14.5f, 14.4f, 14.6f, 14.3f, 12.6f, 10.5f, 9.8f, 10.1f, 10.4f, 10.3f },
                LegAhead = new float[] { 0.0f, 0.2f, 0.3f, 0.2f, -0.3f, -1.4f, -2.9f, -3.9f, -4.5f, -4.6f, -3.7f, -2.3f, -1.2f, -0.3f, 0.0f },
                FootHigh = new float[] { 21.8f, 24.1f, 24.9f, 24.9f, 24.9f, 23.9f, 20.7f, 16.6f, 13.5f, 11.1f, 8.7f },
                FootLong = new float[] { 56.3f },
                FlowAcross = 0.65f,
                WeaponAcross = 0.249f,
            }
        };
    }
}

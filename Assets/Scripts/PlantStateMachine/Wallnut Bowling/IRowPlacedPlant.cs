/// <summary>
/// Cây không đặt theo vị trí ô (isPlant = false, vd Wall-nut Bowling, Bowling Explosion).
/// CreatePlantManager chỉ truyền HÀNG (row) cho cây; cây tự tính toạ độ Y theo hàng.
/// </summary>
public interface IRowPlacedPlant
{
    void SetRow(int row);
}
using System;

public interface IBulletVisual
{
    event Action OnSplatCompleted;

    void Splat();
    void ResetVisual();
}
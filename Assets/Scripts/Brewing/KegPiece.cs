using UnityEngine;

/// <summary>술통 그림의 조각 하나. 그리는 순서를 한꺼번에 바꿀 수 있게 자기 순서 차이를 기억한다.</summary>
public class KegPiece : MonoBehaviour
{
    public int orderOffset;

    private SpriteRenderer cachedRenderer;

    public SpriteRenderer Renderer
    {
        get
        {
            if (cachedRenderer == null) cachedRenderer = GetComponent<SpriteRenderer>();
            return cachedRenderer;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이송 기계. 끓이기가 끝난 솥의 원액을 플레이어가 고른 발효통으로 옮기는 중계기다.
/// 솥에서 원액(WortData)을 꺼내 발효통의 InjectWort()에 넘기고, 솥은 비워진다.
/// 연결 대상은 씬 설정 도구가 SetTargets()로 넣어 주고, 비어 있으면 씬에서 찾아서 쓴다.
/// </summary>
public class TransferMachine : MonoBehaviour, IInteractable
{
    [SerializeField] private List<BoilKettle> kettles = new List<BoilKettle>();
    [SerializeField] private List<FermentationTank> tanks = new List<FermentationTank>();

    public IReadOnlyList<BoilKettle> Kettles
    {
        get { EnsureTargets(); return kettles; }
    }

    public IReadOnlyList<FermentationTank> Tanks
    {
        get { EnsureTargets(); return tanks; }
    }

    public void SetTargets(List<BoilKettle> newKettles, List<FermentationTank> newTanks)
    {
        kettles = newKettles ?? new List<BoilKettle>();
        tanks = newTanks ?? new List<FermentationTank>();
    }

    private void EnsureTargets()
    {
        kettles.RemoveAll(k => k == null);
        tanks.RemoveAll(t => t == null);

        if (kettles.Count == 0)
        {
            kettles.AddRange(FindObjectsByType<BoilKettle>());
            kettles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
        if (tanks.Count == 0)
        {
            tanks.AddRange(FindObjectsByType<FermentationTank>());
            tanks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
    }

    /// <summary>이 솥의 원액을 이 발효통으로 보낼 수 있는지.</summary>
    public bool CanTransfer(BoilKettle kettle, FermentationTank tank)
    {
        return kettle != null && tank != null && kettle.HasWort && tank.IsEmpty;
    }

    /// <summary>
    /// 솥의 원액을 발효통에 주입하고 발효를 시작시킨다. 성공하면 솥은 빈 상태가 된다.
    /// </summary>
    public bool TryTransfer(BoilKettle kettle, FermentationTank tank)
    {
        if (!CanTransfer(kettle, tank)) return false;

        // 발효통이 받는 데 성공한 뒤에만 솥에서 원액을 꺼낸다 (실패해도 원액이 사라지지 않게)
        if (!tank.InjectWort(kettle.PeekWort()))
        {
            Debug.LogError("[TransferMachine] 발효통 주입에 실패했습니다.");
            return false;
        }

        kettle.TakeWort();
        return true;
    }

    // ═══════════════════════════════════════════════════════════
    //  IInteractable
    // ═══════════════════════════════════════════════════════════

    public string GetPromptText()
    {
        return "[E] 이송 기계 사용";
    }

    public void Interact(GameObject player)
    {
        if (BrewingUIManager.Instance != null) BrewingUIManager.Instance.OpenTransfer(this);
    }
}

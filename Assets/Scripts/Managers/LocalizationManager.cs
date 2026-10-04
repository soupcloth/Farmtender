using System;
using System.Collections.Generic;
using UnityEngine;

public partial class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance { get; private set; }

    public enum Language
    {
        Korean,
        English
    }

    public Language currentLanguage = Language.English;

    private Dictionary<string, Dictionary<Language, string>> localizationData = new Dictionary<string, Dictionary<Language, string>>();

    public event Action OnLanguageChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        InitializeTestData();
        InitializeBrewingData(); // LocalizationManager.Brewing.cs
    }

    private void InitializeTestData()
    {
        localizationData["ui_save"] = new Dictionary<Language, string>
        {
            { Language.Korean, "저장하기" },
            { Language.English, "SAVE" }
        };

        localizationData["ui_settings"] = new Dictionary<Language, string>
        {
            { Language.Korean, "환경설정" },
            { Language.English, "SETTINGS" }
        };

        localizationData["ui_back"] = new Dictionary<Language, string>
        {
            { Language.Korean, "뒤로" },
            { Language.English, "BACK" }
        };
        
        localizationData["ui_continue"] = new Dictionary<Language, string>
        {
            { Language.Korean, "계속하기" },
            { Language.English, "CONTINUE" }
        };
        
        localizationData["ui_mainmenu"] = new Dictionary<Language, string>
        {
            { Language.Korean, "메인메뉴로 돌아가기" },
            { Language.English, "MAIN MENU" }
        };
        
        localizationData["ui_quit"] = new Dictionary<Language, string>
        {
            { Language.Korean, "게임종료" },
            { Language.English, "QUIT GAME" }
        };

        localizationData["ui_resolution"] = new Dictionary<Language, string>
        {
            { Language.Korean, "해상도 설정" },
            { Language.English, "RESOLUTION" }
        };

        localizationData["ui_language"] = new Dictionary<Language, string>
        {
            { Language.Korean, "언어 설정" },
            { Language.English, "LANGUAGE" }
        };

        localizationData["ui_scale"] = new Dictionary<Language, string>
        {
            { Language.Korean, "UI 크기 조절" },
            { Language.English, "UI SCALE" }
        };
        
        localizationData["ui_volume"] = new Dictionary<Language, string>
        {
            { Language.Korean, "사운드 설정" },
            { Language.English, "VOLUME" }
        };

        localizationData["ui_fullscreen"] = new Dictionary<Language, string>
        {
            { Language.Korean, "전체화면" },
            { Language.English, "FULLSCREEN" }
        };

        localizationData["ui_warning_exit"] = new Dictionary<Language, string>
        {
            { Language.Korean, "저장하지 않은 게임 내용은 사라집니다.\n저장하시겠습니까?" },
            { Language.English, "UNSAVED PROGRESS WILL BE LOST.\nDO YOU WANT TO SAVE?" }
        };

        localizationData["crop_wheat"] = new Dictionary<Language, string>
        {
            { Language.Korean, "밀" },
            { Language.English, "WHEAT" }
        };

        localizationData["crop_hop"] = new Dictionary<Language, string>
        {
            { Language.Korean, "홉" },
            { Language.English, "HOP" }
        };

        // 안내 패널
        localizationData["guide_title"] = new Dictionary<Language, string>
        {
            { Language.Korean, "--- 조작 가이드 ---" },
            { Language.English, "--- KEY GUIDE ---" }
        };
        localizationData["guide_move"] = new Dictionary<Language, string>
        {
            { Language.Korean, "WASD / 방향키 : 이동" },
            { Language.English, "WASD / ARROW KEYS : MOVE" }
        };
        localizationData["guide_pause"] = new Dictionary<Language, string>
        {
            { Language.Korean, "ESC : 일시정지 / 닫기" },
            { Language.English, "ESC : PAUSE / CLOSE" }
        };
        localizationData["guide_run"] = new Dictionary<Language, string>
        {
            { Language.Korean, "Shift : 달리기" },
            { Language.English, "SHIFT : RUN" }
        };
        localizationData["guide_hoe"] = new Dictionary<Language, string>
        {
            { Language.Korean, "우클릭 / Space : 밭 매기(땅갈기)" },
            { Language.English, "RIGHT CLICK / SPACE : TILL DIRT" }
        };
        localizationData["guide_quickslot_num"] = new Dictionary<Language, string>
        {
            { Language.Korean, "1 ~ 0 (1~10) : 퀵슬롯 직접 지정" },
            { Language.English, "1 ~ 0 (1~10) : SELECT QUICKSLOT" }
        };
        localizationData["guide_quickslot_scroll"] = new Dictionary<Language, string>
        {
            { Language.Korean, "마우스 스크롤 : 퀵슬롯 선택" },
            { Language.English, "MOUSE SCROLL : CHANGE QUICKSLOT" }
        };
        // [Fix #8] 실제 심기 키는 F인데 안내에는 "좌클릭/E : ...심기"로 적혀 있어서
        // 조작 안내와 실제 조작이 어긋나 있었음. "심기"를 이 문구에서 빼고,
        // 아래 guide_plant 항목으로 F키 안내를 별도로 추가.
        localizationData["guide_interact"] = new Dictionary<Language, string>
        {
            { Language.Korean, "좌클릭 / E : 상호작용 (문열기/수확)" },
            { Language.English, "LEFT CLICK / E : INTERACT (DOOR/HARVEST)" }
        };
        localizationData["guide_plant"] = new Dictionary<Language, string>
        {
            { Language.Korean, "F : 심기" },
            { Language.English, "F : PLANT" }
        };
        // [Fix #8] Tab 키는 실제로 인벤토리 토글에 매핑되어 있지 않은데
        // 안내 문구에는 "I / Tab"으로 적혀 있어서 수정.
        localizationData["guide_inventory"] = new Dictionary<Language, string>
        {
            { Language.Korean, "I : 인벤토리" },
            { Language.English, "I : INVENTORY" }
        };
        localizationData["guide_help"] = new Dictionary<Language, string>
        {
            { Language.Korean, "F1 : 도움말 켜기/끄기" },
            { Language.English, "F1 : TOGGLE HELP" }
        };
    }

    public string GetText(string key)
    {
        if (localizationData.TryGetValue(key, out var langDict))
        {
            if (langDict.TryGetValue(currentLanguage, out var text))
            {
                return text;
            }
        }
        return key; // 기본적으로 키를 반환
    }

    public void SetLanguage(int index)
    {
        if (index >= 0 && index < Enum.GetValues(typeof(Language)).Length)
        {
            currentLanguage = (Language)index;
            OnLanguageChanged?.Invoke();
        }
    }
}

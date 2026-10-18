using System.Collections.Generic;

// 양조 시스템(솥/발효통/레시피/재료)의 번역 데이터. LocalizationManager.cs와 충돌하지 않게 별도 파일로 분리했다.
// {0}, {1}은 string.Format 자리표시자다 (BrewingUtil.F 로 채운다).
public partial class LocalizationManager
{
    private void InitializeBrewingData()
    {
        // ── 아이템 ──
        Add("crop_grape", "포도", "GRAPE");
        Add("crop_barley", "보리", "BARLEY");
        Add("bev_beer", "맥주", "BEER");
        Add("bev_wine", "와인", "WINE");
        Add("bev_whiskey", "위스키", "WHISKEY");

        // ── 레시피 / 카테고리 ──
        Add("brew_cat_beer", "맥주", "BEER");
        Add("brew_cat_wine", "와인", "WINE");
        Add("brew_cat_whiskey", "위스키", "WHISKEY");
        Add("recipe_beer", "맥주", "BEER");
        Add("recipe_wine", "와인", "WINE");
        Add("recipe_whiskey", "위스키", "WHISKEY");
        Add("recipe_beer_desc", "밀의 단맛과 홉의 쌉쌀함이 어우러진 기본 맥주.", "A BASIC BEER WITH SWEET WHEAT AND BITTER HOPS.");
        Add("recipe_wine_desc", "포도를 눌러 발효한 달콤한 와인.", "A SWEET WINE FERMENTED FROM PRESSED GRAPES.");
        Add("recipe_whiskey_desc", "보리와 밀을 오래 끓여 만든 독한 술.", "A STRONG SPIRIT MADE FROM BARLEY AND WHEAT.");

        // ── 솥 / 발효통 이름 ──
        Add("brew_kettle_left", "왼쪽 솥", "LEFT KETTLE");
        Add("brew_kettle_center", "가운데 솥", "CENTER KETTLE");
        Add("brew_kettle_right", "오른쪽 솥", "RIGHT KETTLE");
        Add("brew_tank", "발효통 {0}", "TANK {0}");

        // ── 상태 (오브젝트 위 글자 / 목록) ──
        Add("brew_status_empty", "비어 있음", "EMPTY");
        Add("brew_status_loading", "재료 투입 중", "ADDING INGREDIENTS");
        Add("brew_status_igniting", "점화 중", "IGNITING");
        Add("brew_status_boiling", "{0} 끓이는 중", "BOILING {0}");
        Add("brew_status_done", "{0} 원액 완료", "{0} WORT READY");
        Add("brew_status_wait", "이송 대기", "READY TO TRANSFER");
        Add("brew_status_transferring", "이송 중...", "TRANSFERRING...");
        Add("brew_status_shipping", "옮기는 중", "MOVING");
        Add("brew_status_at_bar", "바 선반에 있음", "AT THE BAR");
        Add("brew_tank_fermenting", "{0} 발효 중", "FERMENTING {0}");
        Add("brew_tank_ready", "{0} 완성!", "{0} READY!");

        // ── 상호작용 안내 ──
        Add("brew_prompt_select", "[E] {0}: 레시피 선택", "[E] {0}: SELECT RECIPE");
        Add("brew_prompt_load", "[E] {0}: 재료 투입", "[E] {0}: ADD INGREDIENTS");
        Add("brew_prompt_ignite", "[E] {0}: 점화하기", "[E] {0}: IGNITE");
        Add("brew_prompt_boiling", "[E] {0}: 끓이는 중 ({1})", "[E] {0}: BOILING ({1})");
        Add("brew_prompt_done", "[E] {0}: 발효통으로 보내기", "[E] {0}: SEND TO TANK");
        Add("brew_prompt_ship", "[E] {0}: 바 선반으로 보내기", "[E] {0}: SEND TO BAR");
        Add("bar_keg_prompt_pour", "[F/우클릭] {0} 뽑기 ({1}/{2})   [E/좌클릭] 지하로 내리기", "[F/RMB] POUR {0} ({1}/{2})   [E/LMB] SEND DOWN");
        Add("bar_keg_prompt_lower", "{0}번 자리 (빈 통)   [E] 지하로 내리기", "SLOT {0} (EMPTY TANK)   [E] SEND DOWN");
        Add("bar_keg_prompt_reserved", "{0}번 자리: 발효통을 옮기는 중", "SLOT {0}: TANK MOVING");
        Add("bar_keg_prompt_empty", "{0}번 자리: 비어 있음", "SLOT {0}: EMPTY");
        Add("serve_prompt", "[F/우클릭] {0} 내놓기", "[F/RMB] SERVE {0}");
        Add("serve_prompt_missing", "손님이 {0}을(를) 원해요 (가진 것 없음)", "WANTS {0} (YOU HAVE NONE)");
        Add("serve_prompt_drinking", "{0} 마시는 중", "DRINKING {0}");
        Add("brew_prompt_collect", "[E] 수확하기 ({0} x{1})", "[E] COLLECT ({0} x{1})");
        Add("brew_prompt_full", "{0}: 인벤토리가 가득 찼습니다", "{0}: INVENTORY FULL");

        // ── UI ──
        Add("brew_ui_select_recipe", "레시피를 선택하세요", "SELECT A RECIPE");
        Add("brew_ui_no_recipes", "사용할 수 있는 레시피가 없습니다.", "NO RECIPES AVAILABLE.");
        Add("brew_ui_recipe_time", "(끓임 {0}시간 / 발효 {1}시간)", "(BOIL {0}H / FERMENT {1}H)"); // 게임 시간 기준
        Add("brew_ui_add_ingredients", "{0} - 재료를 넣으세요", "{0} - ADD INGREDIENTS");
        Add("brew_ui_owned", "보유 {0}", "OWNED {0}");
        Add("brew_ui_all", "전부", "ALL");
        Add("brew_ui_add_all", "모두 넣기", "ADD ALL");
        Add("brew_ui_tap_hint", "재료를 누르면 하나씩 들어갑니다", "CLICK AN INGREDIENT TO ADD ONE");
        Add("brew_ui_cancel", "이전으로", "BACK");
        Add("brew_ui_cancel_full", "인벤토리가 가득 차서 재료를 돌려줄 수 없습니다.", "INVENTORY FULL. CANNOT RETURN INGREDIENTS.");
        Add("brew_ui_ignite_title", "{0} - 솥에 불을 붙이세요", "{0} - LIGHT THE KETTLE");
        Add("brew_ui_ignite_desc", "바가 노란 구간에 왔을 때 스페이스바! (3번 연속 성공)", "PRESS SPACE WHEN THE BAR HITS THE YELLOW ZONE! (3 IN A ROW)");
        Add("brew_ui_ignite_round", "{0} / {1}", "{0} / {1}");
        Add("brew_ui_ignite_hint", "스페이스바를 누르세요", "PRESS SPACE");
        Add("brew_ui_ignite_failed", "점화에 실패했습니다. 재료를 돌려받았습니다.", "IGNITION FAILED. INGREDIENTS RETURNED.");
        Add("brew_ui_ignite_retry", "점화 실패! 인벤토리가 가득 차 재료를 돌려줄 수 없어 다시 도전합니다.", "IGNITION FAILED. INVENTORY FULL, SO TRY AGAIN.");
        Add("brew_ui_remaining", "남은 시간 {0} (게임 시간)", "TIME LEFT {0} (GAME TIME)");
        Add("brew_ui_boil_hint", "끓이는 동안 다른 솥도 사용할 수 있습니다.", "YOU CAN USE OTHER KETTLES WHILE THIS ONE BOILS.");
        Add("brew_ui_choose_tank", "원액을 보낼 발효통을 선택하세요 (빈 통)", "CHOOSE AN EMPTY TANK FOR THE WORT");
        Add("brew_ui_transfer", "이송 시작", "TRANSFER");
        Add("brew_ui_transferred", "{0} 원액을 {1}(으)로 보냈습니다. 발효가 시작됩니다.", "{0} WORT SENT TO {1}. FERMENTATION STARTED.");
        Add("brew_ui_transfer_failed", "이송에 실패했습니다.", "TRANSFER FAILED.");
        Add("brew_ui_pours", "{0}회", "{0} POURS");
        Add("brew_ui_shelf_title", "바 선반", "BAR SHELF");
        Add("brew_ui_choose_slot", "발효통을 올려 보낼 바 선반 자리를 고르세요 (빈 자리)", "CHOOSE AN EMPTY BAR SHELF SLOT");
        Add("brew_ui_shelf_full", "선반이 가득 찼습니다. 먼저 내릴 통을 고르세요 (그 자리로 올라갑니다)", "SHELF FULL. CHOOSE A TANK TO SEND DOWN FIRST");
        Add("brew_ui_choose_lower", "지하로 내릴 발효통을 고르세요", "CHOOSE A TANK TO SEND DOWN");
        Add("brew_ui_slot_empty", "빈 자리", "EMPTY");
        Add("brew_ui_slot_reserved", "옮기는 중", "MOVING");
        Add("brew_ui_send", "올려 보내기", "SEND UP");
        Add("brew_ui_lower", "내리기", "SEND DOWN");
        Add("brew_ui_swap", "내리고 올려 보내기", "SWAP");
        Add("brew_ui_send_failed", "시작하지 못했습니다.", "COULD NOT START.");
        Add("brew_ui_belt_busy", "컨베이어 벨트가 다른 발효통을 옮기는 중입니다.", "THE CONVEYOR IS MOVING ANOTHER TANK.");
        Add("brew_ui_no_shelf", "바 선반을 찾을 수 없습니다.", "BAR SHELF NOT FOUND.");
        Add("tablet_balance", "잔고", "BALANCE"); // 태블릿 HUD
        Add("tablet_close_hint", "R : 닫기   ESC : 뒤로", "R : CLOSE   ESC : BACK");
        Add("tablet_home", "< 홈", "< HOME");
        Add("tablet_app_store", "상점", "STORE");
        Add("tablet_app_kegs", "술 관리", "KEGS"); // 태블릿 술 관리 앱
        Add("kegs_section_ready", "숙성 완료 (지하)", "READY (BASEMENT)");
        Add("kegs_section_shelf", "바 선반", "BAR SHELF");
        Add("kegs_ready_line", "{0}  {1} · {2}잔", "{0}  {1} · {2} POURS");
        Add("kegs_none_ready", "숙성이 끝난 통이 없습니다.", "NO TANKS READY.");
        Add("kegs_raise", "올리기", "SEND UP");
        Add("kegs_lower", "내리기", "SEND DOWN");
        Add("kegs_shelf_full", "선반 가득", "SHELF FULL");
        Add("kegs_shelf_line", "{0}번  {1} {2}/{3}잔", "#{0}  {1} {2}/{3}");
        Add("kegs_shelf_line_empty_tank", "{0}번  빈 통", "#{0}  EMPTY TANK");
        Add("kegs_shelf_line_moving", "{0}번  옮기는 중", "#{0}  MOVING");
        Add("kegs_shelf_line_free", "{0}번  비어 있음", "#{0}  FREE");
        Add("kegs_busy", "운반 중입니다. 패드를 닫으면 움직입니다.", "DELIVERY IN PROGRESS. CLOSE THE PAD TO CONTINUE.");
        Add("kegs_hint", "한 번에 한 통씩 옮깁니다. 패드를 닫으면 운반이 시작됩니다.", "ONE TANK AT A TIME. DELIVERY STARTS WHEN THE PAD IS CLOSED.");
        Add("store_tab_new", "신품", "NEW");
        Add("store_tab_used", "중고", "USED");
        Add("store_empty_new", "아직 판매 중인 신품이 없습니다.", "NO NEW ITEMS FOR SALE YET.");
        Add("store_empty_used", "아직 판매 중인 중고품이 없습니다.", "NO USED ITEMS FOR SALE YET.");
        Add("guide_tablet", "R / 태블릿 클릭 : 태블릿 열기", "R / CLICK TABLET : OPEN TABLET");
        Add("currency_name", "홉달러", "HOP DOLLAR"); // 화폐 이름. 금액 앞에 "HOP$"를 붙여 표기한다 (MoneyUI)
        Add("brew_ui_close", "닫기 (ESC)", "CLOSE (ESC)");
    }

    private void Add(string key, string korean, string english)
    {
        localizationData[key] = new Dictionary<Language, string>
        {
            { Language.Korean, korean },
            { Language.English, english }
        };
    }
}

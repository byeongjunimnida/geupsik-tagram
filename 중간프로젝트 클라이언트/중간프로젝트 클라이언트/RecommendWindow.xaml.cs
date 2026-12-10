using System;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace 중간프로젝트_클라이언트
{
    /// <summary>
    /// AI 다음 달 식단 추천 (영양사 대시보드의 🤖 버튼으로 열림)
    ///  C# 서버(GET /api/recommend) → AI 를 거쳐 결과를 받아 보여줌
    ///
    ///  화면 상태 3가지 : 처음 안내(EmptyPanel) → 로딩(LoadingPanel) → 결과(ResultScroll)
    /// </summary>
    public partial class RecommendWindow : Window
    {
        private const double MaxBarWidth = 90;   // 인기 메뉴 막대 최대 길이 (XAML 의 막대 칸 너비와 같게)

        private readonly int _year;
        private readonly int _month;

        public RecommendWindow()
        {
            InitializeComponent();

            var next = DateTime.Today.AddMonths(1);
            _year = next.Year;
            _month = next.Month;
            TxtSub.Text = $"{AppSession.CurrentUser.SchoolName} · {_year}년 {_month}월 식단";
        }

        // ================================================================
        //  추천 받기
        // ================================================================
        private async void BtnRun_Click(object sender, RoutedEventArgs e)
        {
            string meal = RbBreakfast.IsChecked == true ? "조식"
                        : RbDinner.IsChecked == true ? "석식"
                        : "중식";
            int days = Rb10.IsChecked == true ? 10 : 5;

            SetBusy(true);
            ShowPanel(LoadingPanel);
            try
            {
                var result = await ApiService.GetRecommendAsync(
                    AppSession.CurrentUser.SchoolName, _year, _month, meal, days);

                if (result == null)
                {
                    ShowPanel(EmptyPanel);
                    return;
                }

                ShowResult(result);
                ShowPanel(ResultScroll);
                ResultScroll.ScrollToTop();
                TxtRunLabel.Text = "다시 추천";
            }
            catch (Exception ex)
            {
                // 결과가 이미 있으면 그대로 두고, 없으면 처음 화면으로
                ShowPanel(DaysList.ItemsSource != null ? (FrameworkElement)ResultScroll : EmptyPanel);
                AlertWindow.Show(ex.Message, "AI 추천", AlertWindow.AlertType.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>처음 안내 / 로딩 / 결과 중 하나만 보이게</summary>
        private void ShowPanel(FrameworkElement panel)
        {
            EmptyPanel.Visibility = panel == EmptyPanel ? Visibility.Visible : Visibility.Collapsed;
            LoadingPanel.Visibility = panel == LoadingPanel ? Visibility.Visible : Visibility.Collapsed;
            ResultScroll.Visibility = panel == ResultScroll ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>요청 중에는 옵션·버튼 잠그기</summary>
        private void SetBusy(bool busy)
        {
            BtnRun.IsEnabled = !busy;
            RbBreakfast.IsEnabled = RbLunch.IsEnabled = RbDinner.IsEnabled = !busy;
            Rb5.IsEnabled = Rb10.IsEnabled = !busy;
        }

        // ================================================================
        //  결과 채우기
        // ================================================================
        private void ShowResult(RecommendInfo r)
        {
            // ----- AI 실패 안내 -----
            bool hasError = !string.IsNullOrEmpty(r.AiError);
            ErrorBanner.Visibility = hasError ? Visibility.Visible : Visibility.Collapsed;
            TxtAiError.Text = r.AiError ?? "";

            // ----- 요약 숫자 -----
            TxtPeriod.Text = $"{ShortDate(r.AnalyzedFrom)} ~ {ShortDate(r.AnalyzedTo)}";
            TxtMealCount.Text = $"{r.MealCountAnalyzed}끼";
            TxtKcal.Text = r.AverageCalories > 0 ? $"{r.AverageCalories:#,0} kcal" : "-";
            TxtTopMenu.Text = r.LikedMenus.Count == 0 ? "-" : r.LikedMenus[0].Name;

            // ----- AI 요약 -----
            TxtSummary.Text = string.IsNullOrWhiteSpace(r.Summary)
                ? "AI 요약이 없어요. 아래 분석 결과를 참고해 주세요."
                : r.Summary;

            // ----- 추천 식단 -----
            TxtDaysSub.Text = r.Days.Count == 0
                ? "AI 추천 식단이 없어요"
                : $"{r.Month}월 {r.MealType} · 평일 {r.Days.Count}일";
            DaysList.ItemsSource = r.Days;

            // ----- AI 의견 -----
            LikedPointsList.ItemsSource = r.LikedPoints;
            ImprovePointsList.ItemsSource = r.ImprovePoints;

            // ----- 인기 메뉴 (순위 + 막대 길이 계산) -----
            double maxAvg = r.LikedMenus.Count == 0 ? 1 : Math.Max(r.LikedMenus.Max(m => m.AvgLikes), 0.01);
            for (int i = 0; i < r.LikedMenus.Count; i++)
            {
                var m = r.LikedMenus[i];
                m.Rank = i + 1;
                m.BarWidth = Math.Max(4, MaxBarWidth * m.AvgLikes / maxAvg);
            }
            LikedList.ItemsSource = r.LikedMenus.Take(10).ToList();
            TxtNoLiked.Visibility = r.LikedMenus.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // ----- 반응 낮은 메뉴 -----
            LowList.ItemsSource = r.LowMenus.Take(10).ToList();
            TxtNoLow.Visibility = r.LowMenus.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // ----- 영양 -----
            NutritionList.ItemsSource = r.Nutrition;
            TxtNutritionAdvice.Text = r.NutritionAdvice;
            AdviceBox.Visibility = string.IsNullOrWhiteSpace(r.NutritionAdvice) ? Visibility.Collapsed : Visibility.Visible;

            TxtModel.Text = string.IsNullOrEmpty(r.AiModel) ? "" : "AI 모델 · " + r.AiModel;
        }

        /// <summary>"2026-09-01" → "9/1"</summary>
        private static string ShortDate(string date)
        {
            DateTime d;
            return DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? $"{d.Month}/{d.Day}"
                : date;
        }
    }
}
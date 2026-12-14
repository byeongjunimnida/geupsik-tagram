# 급식타그램

학교 급식을 달력으로 보고, 메뉴마다 좋아요와 코멘트로 의견을 나누는 Windows 프로그램입니다.
쌓인 반응을 AI가 분석해 코멘트를 요약하고, 영양사에게 다음 달 식단을 추천합니다.

- 2026 하반기 오픈소스 AI·SW 활용 경진대회 출품작 (1조)
- 학생·학부모·영양사 계정에 따라 다른 화면을 보여 줍니다.

## 화면

| 로그인 | 홈 |
|---|---|
| <img src="docs/images/login.png" width="300"> | ![홈](docs/images/home.png) |

| 월별 급식 달력 | 급식 상세 (메뉴·영양 정보·좋아요) |
|---|---|
| ![달력](docs/images/calendar.png) | ![급식 상세](docs/images/meal_detail.png) |

| 이달의 급식 TOP 3 | 영양사 대시보드 |
|---|---|
| ![이달의 급식](docs/images/monthly_best.png) | ![영양사 대시보드](docs/images/nutritionist_dashboard.png) |

| AI 다음 달 식단 추천 | 추천 근거 (인기·비인기 메뉴, 영양 평균) |
|---|---|
| ![AI 추천](docs/images/ai_recommend.png) | ![추천 근거](docs/images/ai_recommend_analysis.png) |

**AI 코멘트 요약**: 한 끼에 달린 코멘트를 긍정·부정 의견과 키워드로 정리합니다.

![코멘트 요약](docs/images/comment_summary.png)

## 주요 기능

- 로그인·회원가입 (학생 / 학부모 / 영양사)
- NEIS 급식 OpenAPI에서 학교별 한 달 치 급식을 받아 저장
- 월별 달력 (조식·중식·석식), 메뉴 상세와 영양 정보
- 메뉴별 좋아요·코멘트, 이달의 급식 TOP 3
- AI 코멘트 요약: 코멘트를 긍정·부정, 좋았던 점, 개선할 점으로 정리
- AI 다음 달 식단 추천: 지난 3개월의 좋아요·영양 통계를 근거로 LLM이 식단을 제안

## AI 식단 추천 방식

1. 지난 3개월 급식과 좋아요를 DB에서 읽습니다.
2. `MenuAnalyzer`가 메뉴별 평균 좋아요와 영양소별 한 끼 평균을 계산합니다. (이 단계는 AI가 아닌 단순 계산)
3. 계산 결과를 글로 정리해 LLM에게 근거로 주고, 식단을 JSON으로 받습니다.
4. 날짜는 AI가 틀릴 수 있어 서버가 직접 붙입니다. AI 호출이 실패해도 분석 결과는 그대로 보여 줍니다.

LLM은 OpenAI 형식(`chat/completions`)을 쓰는 서버면 어디든 연결할 수 있습니다(학교 AI 서버 또는 OpenAI).

## 기술 스택

| 영역 | 사용 |
|---|---|
| 클라이언트 | C#, WPF (.NET Framework 4.8), MVVM |
| 서버 | ASP.NET Core 8 Web API |
| DB | MySQL 8 |
| 외부 API | NEIS 급식식단정보 OpenAPI, OpenAI 호환 LLM API |

## 폴더 구성

| 폴더 | 내용 |
|---|---|
| `중간프로젝트 클라이언트/` | WPF 클라이언트 |
| `중간프로젝트/` | SchoolmealAPI 서버 (Controllers, Services, Repositories) |

## 실행 방법

1. MySQL에 `schoolmeal` 데이터베이스를 준비합니다.
2. `중간프로젝트/중간프로젝트/appsettings.example.json`을 복사해 같은 폴더에 `appsettings.json`으로 저장하고,
   DB 비밀번호, NEIS API 키, AI 서버 주소·키·모델 이름을 입력합니다. (이 파일은 저장소에 올라가지 않습니다)
3. `중간프로젝트/중간프로젝트.sln`을 열어 서버를 실행합니다.
4. `중간프로젝트 클라이언트/중간프로젝트 클라이언트.sln`을 열어 클라이언트를 실행합니다.

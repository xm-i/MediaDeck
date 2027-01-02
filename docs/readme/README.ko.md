<p align="center">
  <img src="../../MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="../../README.md">English</a> ・
  <a href="README.ja.md">日本語</a> ・
  <a href="README.zh-Hans.md">简体中文</a> ・
  <a href="README.zh-Hant.md">繁體中文</a> ・
  <b>한국어</b> ・
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">공식 웹사이트</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: 사진 라이브러리를 둘러보고 태그 검색으로 범위를 좁힌 뒤 사진을 여는 모습" />
</p>

---

MediaDeck은 Windows용 무료 오픈 소스 미디어 관리 앱입니다. 사진, 동영상, PDF, ZIP 파일이 들어 있는 폴더를 등록하기만 하면 PC에 빠르게 검색할 수 있는 라이브러리를 만듭니다. 원하는 방식으로 태그를 지정하고, 해상도, 등급, 날짜로 필터링하고, 사진을 찍은 장소를 지도에서 확인하고, 파일이 바뀌어도 라이브러리를 깔끔하게 유지할 수 있습니다. 항목이 수만 개여도 쾌적합니다.

## MediaDeck을 선택하는 이유

- **파일은 원래 위치에 그대로 있습니다.** MediaDeck은 등록한 폴더를 읽기만 합니다. 가져오거나 복사하거나 업로드하지 않으며, 라이브러리(데이터베이스와 썸네일)도 PC에 저장됩니다.
- **라이브러리가 커도 빠릅니다.** 불러오는 중에도 결과가 표시되므로 파일이 500개든 50,000개든 스크롤과 검색이 멈추지 않습니다.
- **떠오르는 대로 검색합니다.** 태그, 폴더, 앨범, 장소를 입력하거나 `prop.Width >= 3840`, `prop.Rate > 3`처럼 속성을 비교하고 자유롭게 조합할 수 있습니다.
- **표기가 달라도 찾아내는 태그.** 태그에 발음과 별칭(예: '후지산', 'Mt. Fuji', '富士山')을 지정해 두면 어느 것으로도 찾을 수 있습니다.
- **모든 것을 한곳에서.** 사진(RAW 및 HEIF 포함), 동영상, PDF, ZIP 압축 파일을 같은 라이브러리에서 함께 관리합니다.
- **무료 오픈 소스**(GNU General Public License v3.0)이며, UI는 11개 언어를 지원합니다.

## 기능

### 생각의 속도를 따라오는 검색

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="태그 조건이 있는 검색 표시줄과 prop. 조건(Rate ≥ 3)을 만드는 대화 상자" />

- 검색 조건은 조합할 수 있는 토큰이 됩니다. 태그, 폴더, 앨범, 장소, 단어를 사용할 수 있습니다.
- 한 행 안의 토큰은 AND로, '+ OR'로 추가한 행끼리는 OR로 결합됩니다. 토큰을 마우스 오른쪽 단추로 클릭하거나 `-`로 시작하는 단어를 입력하면 일치하는 항목을 제외할 수 있습니다.
- `prop.`으로 시작하면 해상도, 파일 크기, 등급, 날짜, 미디어 유형 등을 비교할 수 있습니다.
- 필터와 정렬을 사전 설정으로 저장하고 클릭 한 번으로 전환할 수 있습니다.
- 현재 검색 조건을 스마트 앨범으로 저장할 수 있습니다. 앨범 트리에 표시되며 열 때마다 최신 결과를 보여 줍니다.

### 발음과 별칭이 있는 태그

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="검색 제안에 표시된 Mt. Fuji 태그와 발음 및 별칭을 보여 주는 태그 관리 창" />

- 태그를 범주로 정리하고 발음과 별칭을 원하는 만큼 지정할 수 있습니다.
- 태그를 상위 태그 아래에 둘 수 있습니다(예: 동물 > 고양이). 상위 태그로 검색하거나 필터링하면 하위 태그가 지정된 파일도 찾습니다.
- 세부 정보 창에서 여러 파일에 한 번에 태그를 추가할 수 있으며, 입력하는 동안 제안이 표시됩니다.
- 파일에 등급과 메모를 추가하고 이를 기준으로 검색할 수 있습니다.
- Lightroom, digiKam 등에서 사진에 지정한 등급과 키워드를 이미지와 `.xmp` 파일에서 읽어 가져올 수 있습니다. 가져올 내용을 먼저 확인할 수 있으며 원본 파일은 변경하지 않습니다.

### 사진을 찍은 장소를 지도에서 확인

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="사진 핀을 위치별로 묶어 보여 주는 지도 보기" />

- 사진의 위치 정보를 자동으로 읽습니다.
- 가까운 사진은 묶어서 표시되며 확대하면 나뉩니다.
- 주소나 지명으로 검색할 수 있습니다.
- 현재 지도 범위에 있는 모든 항목을 목록으로 볼 수 있습니다.
- 위치 정보가 없는 사진은 지도를 마우스 오른쪽 단추로 클릭하여 위치를 설정할 수 있습니다. 위치는 라이브러리에만 저장되며 파일은 변경되지 않습니다.

### 그룹으로 나누고 원하는 그룹으로 바로 이동

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="폴더별로 그룹화된 그리드와 옆에 있는 접을 수 있는 그룹 목록" />

- 날짜, 폴더, 해상도, 파일 크기, 등급 등으로 그룹화할 수 있습니다.
- 접을 수 있는 그룹 목록으로 큰 라이브러리에서도 원하는 그룹으로 바로 이동할 수 있습니다.

### 탭으로 작업하고 원하는 방식으로 보기

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="제목 표시줄의 여러 탭과 목록 보기 및 세부 정보 창" />

- 그리드, 목록, 세부 정보, 지도, 달력 보기를 언제든지 전환할 수 있습니다.
- 웹 브라우저처럼 탭과 여러 창을 사용할 수 있습니다. 검색 조건, 정렬, 레이아웃은 탭마다 저장됩니다.
- 이미지, 동영상, PDF는 내장 뷰어로 보거나 원하는 앱으로 열 수 있습니다.
- 이미지를 2~4장 선택하고 마우스 오른쪽 단추 메뉴에서 [나란히 비교]를 선택하면 확대와 이동을 동기화하면서 비교할 수 있습니다. 비교 화면에서 바로 등급과 태그를 지정하거나, 후보를 한 장씩 제외해 마지막 한 장으로 좁힐 수 있습니다.
- 썸네일 위치에서 바로 시작할 수 있습니다. 동영상은 썸네일에 표시된 장면부터 재생하고, PDF와 압축 파일은 썸네일로 사용된 페이지부터 엽니다. 시작 위치를 지정할 수 있는 외부 프로그램에서도 같은 방식으로 열 수 있습니다.
- 그리드에서 동영상 위에 마우스 포인터를 올리기만 해도 소리 없는 미리 보기가 재생됩니다. 설정에서 끌 수도 있습니다.

### 휴대폰이나 태블릿에서 보기

- 메뉴에서 '웹 뷰어'를 시작하고 QR 코드를 스캔하면 브라우저에서 라이브러리가 열립니다. 기기에 앱을 설치할 필요가 없습니다.
- 태그와 폴더 제안을 활용해 검색하고, 정렬을 바꾸고, 사진과 동영상을 볼 수 있습니다.
- HEIC, RAW, MKV, WMV처럼 브라우저에서 표시할 수 없는 형식은 즉시 변환됩니다.
- 같은 로컬 네트워크에 있는 기기만 연결할 수 있습니다. PIN을 필수로 하거나 HTTPS를 사용할 수도 있습니다. 집과 같이 신뢰할 수 있는 네트워크에서만 사용하세요.

### 라이브러리를 깔끔하게 유지

| 중복 파일 찾기 | 파일 동기화 확인 |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="내용이 같은 파일을 보여 주는 중복 파일 찾기 창" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="MediaDeck 외부에서 이동하거나 삭제한 파일을 보여 주는 창" /> |

- 파일 이름이 달라도 내용이 같은 파일을 찾습니다.
- 파일 탐색기에서 이동하거나 이름을 바꾸거나 삭제한 파일을 감지하며, 어떤 변경 사항을 적용할지 선택할 수 있습니다.
- 동영상의 원하는 장면을 썸네일로 선택하거나 썸네일을 일괄적으로 다시 만들 수 있습니다.
- '통계'에서 유형별 개수와 크기, 연도별 사진 수, 자주 사용하는 태그를 확인할 수 있습니다. 태그가 없는 파일 등의 항목을 클릭하면 해당 조건으로 검색합니다.

### Windows와 잘 어울리는 디자인

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="밝은 테마와 어두운 테마, 서로 다른 강조 색을 적용한 MediaDeck" />

- Fluent 디자인을 바탕으로 밝은 테마와 어두운 테마, 강조 색을 선택할 수 있습니다.
- 영어, 일본어, 중국어 간체, 중국어 번체, 한국어, 독일어, 스페인어, 프랑스어, 포르투갈어(브라질), 러시아어, 이탈리아어를 지원합니다.
- 앱에서 바로 업데이트할 수 있습니다(Microsoft Store 버전과 포터블 버전 모두).

## 지원하는 파일

| 유형 | 형식 |
| --- | --- |
| 이미지 | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm 등(WebP, PSD, RAW는 새로 설치한 경우에만 대상 확장명에 포함되므로 기존 사용자는 설정에서 추가하세요) |
| 동영상 | MP4, MKV, AVI, MOV, WebM, WMV 및 FFmpeg에서 읽을 수 있는 기타 형식 |
| PDF | 페이지 미리 보기 및 썸네일 |
| 압축 파일 | ZIP, 7z, RAR(안에 있는 이미지를 썸네일로 사용합니다. 7z와 RAR은 새로 설치한 경우에만 대상 확장명에 포함되므로 기존 사용자는 설정에서 추가하세요) |

## 시작하기

**요구 사항:** Windows 10 버전 1809 이상 또는 Windows 11

1. **설치:** [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4)에서 설치하거나 [GitHub Releases](https://github.com/xm-i/MediaDeck/releases)에서 최신 zip을 다운로드하여 압축을 풉니다.
2. **폴더 추가:** '폴더 관리'에서 폴더를 추가합니다. 백그라운드에서 스캔하므로 바로 둘러볼 수 있습니다.
3. **검색, 태그 지정, 탐색:** 검색 표시줄에 입력하거나, 세부 정보 창에서 태그를 추가하거나, 지도 보기로 전환해 보세요.

## 바로 가기 키

| 키 | 동작 |
| --- | --- |
| `Enter` | 선택한 파일 열기 |
| `F2` | 선택한 파일의 이름 바꾸기(등급과 태그는 유지됨) |
| `Delete` | 선택한 파일을 라이브러리에서 제거(파일 자체는 유지됨) |
| `Ctrl+F` | 검색 표시줄로 이동 |
| `Ctrl+T` | 새 탭 |
| `Ctrl+W` | 탭 닫기 |
| `Ctrl+B` | 왼쪽 창 표시/숨기기 |
| `Ctrl+Shift+B` | 세부 정보 창 표시/숨기기 |
| `Enter` / `Ctrl+Enter` | 왼쪽 창 등에서 선택한 값으로만 검색 / 검색 조건에 추가(클릭 / Ctrl+클릭도 가능) |
| `Alt+←` / `Alt+→` | 검색 기록에서 뒤로 / 앞으로 이동 |
| `←` / `→` | 세부 정보 뷰어에서 이전 / 다음 파일로 이동 |
| `Shift+←` / `Shift+→` | 세부 정보 뷰어에서 동영상을 5초 뒤로 / 앞으로 이동 |
| `F11` | 세부 정보 뷰어에서 전체 화면 미리 보기(`F11` 또는 `Esc`로 종료) |
| `F5` | 세부 정보 뷰어에서 현재 파일부터 슬라이드 쇼 시작(`Space`로 일시 중지, `Esc`로 끝내기) |
| `PageUp` / `PageDown` | 세부 정보 뷰어에서 PDF 또는 ZIP / 7z / RAR 압축 파일의 페이지 넘기기(마우스 휠도 사용 가능) |
| `←` / `→` | 비교 화면에서 등급과 태그를 지정할 이미지 전환(`Esc`로 닫기) |
| `Esc` | MediaDeck에서 연 파일에서 목록으로 돌아가기(열려 있는 동안 세부 정보 뷰어와 같은 키 사용 가능) |
| `1`–`5` / `0` | 그리드, 목록, 세부 정보 뷰어(전체 화면과 슬라이드 쇼 포함), 비교 화면에서 선택한 파일에 등급 지정 / 등급 없음으로 되돌리기(숫자 키패드도 사용 가능) |
| `F1` | 키보드 바로 가기 목록 열기 |
| `Ctrl+,` | 설정 열기 |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | 왼쪽에서 1~8번째 탭 / 마지막 탭으로 전환 |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | 보기 전환(오른쪽 아래 버튼 순서) |
| `Ctrl+R` | 현재 조건으로 다시 검색 |
| `Ctrl++` / `Ctrl+-` | 썸네일 크게 / 작게 |
| `Shift+Delete` | 휴지통으로 이동 |
| `Ctrl+C` / `Ctrl+Shift+C` | 파일 복사 / 파일 경로 복사 |
| `Ctrl+E` | 폴더 열기 |
| `Ctrl+M` | 다른 폴더로 이동 |
| `Ctrl+D` | 나란히 비교 |
| `F` | 즐겨찾기에 추가 / 즐겨찾기에서 제거 |
| `Space` | 동영상 재생 / 일시 중지(슬라이드 쇼 중에는 슬라이드 쇼 일시 중지 / 다시 시작) |
| `M` | 동영상 음소거 / 음소거 해제 |
| `,` / `.` | 동영상을 1프레임 뒤로 / 앞으로 이동 |

## 설정 및 명령줄 옵션

설정은 처음 실행할 때 만들어지며 앱에서 변경할 수 있습니다. 스캔할 폴더와 파일 형식, 한 번에 불러올 개수, 미디어 유형별 외부 프로그램(예: VLC), 썸네일 표시 방법과 크기, 강조 색, 표시 언어를 설정할 수 있습니다. 미디어 유형의 기본값으로 외부 프로그램을 설정하지 않으면 파일은 MediaDeck에서 열립니다.

라이브러리를 특정 폴더에 두려면(설정, 상태 파일, 썸네일, 데이터베이스가 그 아래에 저장됨) `--base`를 사용하여 MediaDeck을 시작합니다.

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`, `--base=<path>`, `/base:<path>` 형식을 모두 사용할 수 있습니다.

## 피드백

버그를 발견했거나 아이디어가 있으신가요? 앱에서 피드백을 보내거나 [이슈](https://github.com/xm-i/MediaDeck/issues)를 등록해 주세요.

## 라이선스

MediaDeck은 [GNU General Public License v3.0](../../LICENSE)(GPL-3.0-only)에 따라 배포됩니다. 각 버전의 소스 코드는 이 리포지토리와 [릴리스 태그](https://github.com/xm-i/MediaDeck/tags)에서 받을 수 있습니다.

v1.2.0까지의 버전은 MIT License로 배포되었으며 계속 해당 라이선스가 적용됩니다.

MediaDeck에서 사용하는 라이브러리와 라이선스는 [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)에 정리되어 있습니다.

스크린샷에 나오는 샘플 사진과 동영상은 [Wikimedia Commons](https://commons.wikimedia.org/)에서 가져온 것입니다(CC BY, CC BY-SA, CC0 또는 퍼블릭 도메인). 저작자와 라이선스는 [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv)에 있습니다.

## 개발

기술 스택, 프로젝트 구성, 빌드 방법은 [영어 README](../../README.md#development)를 참조하세요. 기여자와 AI 도우미를 위한 규칙은 [AGENTS.md](../../AGENTS.md)(일본어)에 있습니다.

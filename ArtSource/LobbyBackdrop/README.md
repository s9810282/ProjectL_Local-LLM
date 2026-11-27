# 로비 배경(LobbyBackdrop) 생성 스크립트

로비 방 바깥(목조 홀·문 밖 마당)을 로비 카메라 값으로 투영해 그리는 Node 스크립트입니다.
결과물은 `Assets/ProjectL/Prefabs/Lobby/Visuals/LobbyBackdrop.png`이고, `Lobby.unity`의 `BackgroundCanvas/LobbyBackground` 이미지가 이 스프라이트를 씁니다.

## 실행

```
node bg.js --draft out_draft.png      # 빠른 확인용 2560x1080
node --max-old-space-size=4096 bg.js LobbyBackdrop.png   # 최종 3840x1620
```

만든 PNG를 위 에셋 경로에 덮어쓰면 됩니다(`.meta`는 그대로 둠). Node만 있으면 되고 외부 패키지는 없습니다.

## 파일

| 파일 | 내용 |
|---|---|
| `bg.js` | 장면(로비를 둘러싼 목조 홀 한 채 + 여정 시작 문 밖의 낮 마당)과 렌더러. 소품은 `buildScene`, 홀 밝기는 `hallLight`, 바닥·모래 색은 `ground`·`sand`에서 고칩니다. 로비 후처리가 중간 밝기를 약 1.4배 밝고 따뜻하게 올리므로 그만큼 어둡고 덜 붉게 칠해 둡니다. |
| `cam.js` | 로비 카메라. 회전·위치·직교 크기 세 값이 `Lobby.unity`의 `LobbyCamera`와 같아야 합니다. |
| `png.js` | PNG 쓰기. |
| `fbx.js`·`mesh.js` | 방 모델 `Assets/ProjectL/Resources/Map/Lobby.fbx`를 읽어 월드 좌표로 바꿉니다. |
| `vis.js` | 화면 네 귀퉁이에서 방에 가려지지 않고 보이는 바닥 좌표 범위를 출력합니다(소품 배치용). |

## 다시 만들어야 하는 경우

- 로비 카메라(자세·투영·크기)가 바뀌면 `cam.js`를 고친 뒤 다시 렌더링합니다.
- 방 모델이나 방 크기가 바뀌면 `bg.js` 위쪽의 방 외곽 값(`LX0`·`LX1`·`LZ0`·`LZ1`)을 고칩니다.
- 그림은 가로 2560 기준(가운데 1920이 16:9 화면)이라, 세로에 맞추고 가로는 비율로 정하는 지금 배치에서 21:9까지 덮습니다.

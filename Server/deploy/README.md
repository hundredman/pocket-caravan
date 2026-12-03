# 바리바리 서버 EC2 배포 (2026-11-28, 12/03 기우의 "AWS 서버 연결 안내"에 맞춤)

게임 접속 주소는 `wss://game.playbaribari.com/ws`, 예비 주소는 `wss://54.180.225.172/ws`입니다. Caddy가 두 주소를 Node.js 서버(`127.0.0.1:8787`)로 연결합니다. 게임 데이터는 DynamoDB, 매일 만드는 백업은 S3에 저장합니다.

서버 코드는 `integration` 브랜치에 있습니다. 콘솔에서 누르는 순서, 이용 제한, 부하 테스트, 돈 한도 장치는 기우의 "바리바리 AWS 서버 연결 안내"를 봅니다.

## 1. AWS 준비 (한 번만)

콘솔에서 해도 되고, AWS CLI면 아래 명령을 씁니다. 리전은 모두 서울(`ap-northeast-2`)입니다.

1. **DynamoDB 테이블**: 이름 `baribari`, 파티션 키 `kind`(문자열), 정렬 키 `id`(문자열), 용량은 온디맨드
   ```
   aws dynamodb create-table --table-name baribari --billing-mode PAY_PER_REQUEST \
     --attribute-definitions AttributeName=kind,AttributeType=S AttributeName=id,AttributeType=S \
     --key-schema AttributeName=kind,KeyType=HASH AttributeName=id,KeyType=RANGE --region ap-northeast-2
   ```
2. **S3 버킷**: 공개 차단을 켠 채로 만들고, `auto/` 파일을 7일 뒤 지우는 수명 주기 규칙을 겁니다
   ```
   aws s3api create-bucket --bucket 버킷이름 --region ap-northeast-2 --create-bucket-configuration LocationConstraint=ap-northeast-2
   aws s3api put-public-access-block --bucket 버킷이름 --public-access-block-configuration BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true
   aws s3api put-bucket-lifecycle-configuration --bucket 버킷이름 --lifecycle-configuration file://s3-lifecycle.json
   ```
3. **IAM 역할** `baribari-ec2`: EC2용 역할을 만들고 `iam-policy.json`을 인라인 정책 `baribari-data`로 붙입니다 (`ACCOUNT_ID` 한 곳, `BUCKET_NAME` 두 곳을 바꿔서). 액세스 키는 만들지 않습니다.
4. **EC2** `baribari-server`: Ubuntu 24.04 **Arm(64비트)**, `t4g.small`, 스토리지 30GiB gp3, 서울, 위 IAM 역할을 붙입니다. 크레딧은 무제한(Unlimited) 그대로.
   - 키 페어 `baribari-key.pem` (다시 못 받으니 잘 둡니다)
   - 보안 그룹: 80·443은 모두에게, 22는 우리 IP(`/32`)에만
     - 80은 두 인증서의 발급·갱신에 씁니다. 닫으면 며칠짜리 IP 인증서가 갱신되지 못하고 끝납니다.
     - 휴대폰 핫스팟처럼 IP가 자주 바뀌면 SSH가 `Connection timed out`으로 끊깁니다. `curl https://checkip.amazonaws.com`으로 지금 IP를 보고 22번 규칙을 그 IP로 고칩니다.
   - 탄력적 IP를 붙입니다
5. **도메인**: `game.playbaribari.com`의 A 레코드는 탄력적 IP `54.180.225.172`를 가리킵니다. 도메인 인증서는 Caddy가, 예비 IP 인증서는 Certbot이 갱신합니다.
6. **예산**: Billing → Budgets에서 월 $35 비용 예산, 실제 80%·100%에 메일 알림

## 2. EC2 안에서 한 번만

내 컴퓨터(`pocket-caravan` 폴더)에서 `deploy/` 폴더를 올리고 들어갑니다. 아래 `KEY`는 `~/Downloads/baribari-key.pem`처럼 키 파일 자리입니다.

```
chmod 400 KEY
scp -i KEY -r Server/deploy ubuntu@54.180.225.172:~/
ssh -i KEY ubuntu@54.180.225.172
```

아래는 **빈 EC2를 처음 구성할 때** 쓰는 순서입니다. 현재 서울 서버에서 게임 코드만 갱신할 때는 3절부터 진행합니다.

```
cd ~/deploy
# Ubuntu Arm64에서 운영과 같은 Node.js 설치
set -e
archive=node-v22.23.5-linux-arm64.tar.xz
base=https://nodejs.org/dist/v22.23.5
curl -fSLO "$base/$archive"
curl -fSLo SHASUMS256.txt "$base/SHASUMS256.txt"
grep -F "  $archive" SHASUMS256.txt | sha256sum --check --strict
sudo install -d /opt/baribari-node22
sudo tar --no-same-owner -xJf "$archive" --strip-components=1 -C /opt/baribari-node22
export PATH=/opt/baribari-node22/bin:$PATH
node -v
npm -v
sudo apt-get update && sudo apt-get install -y caddy

# 서버 자리와 설정: ADMIN_KEY(아래 openssl 값)와 BACKUP_BUCKET(버킷 이름)을 채운다
sudo mkdir -p /opt/baribari && sudo chown ubuntu /opt/baribari
openssl rand -hex 24
sudo cp baribari.env.example /etc/baribari.env && sudo nano /etc/baribari.env && sudo chmod 600 /etc/baribari.env

# 자동 재시작 서비스
sudo cp baribari.service /etc/systemd/system/ && sudo systemctl daemon-reload && sudo systemctl enable baribari
```

**예비 IP 인증서 최초 발급.** 아래 절차는 이 서버에 탄력적 IP가 연결되고 외부에서 80번 포트에 접근할 수 있을 때 실행합니다. 처음에는 HTTP로 인증 파일을 제공하고, 인증서가 준비되면 두 HTTPS 주소를 함께 켭니다.

```sh
set -e
cd ~/deploy
sudo snap install --classic certbot
sudo install -d -m 755 /var/www/baribari-acme
sudo install -d -o root -g caddy -m 750 /etc/caddy/baribari-ip
printf ':80 {\n\troot * /var/www/baribari-acme\n\tfile_server\n}\n' | sudo tee /etc/caddy/Caddyfile >/dev/null
sudo systemctl reload caddy
sudo /snap/bin/certbot certonly --webroot -w /var/www/baribari-acme --ip-address 54.180.225.172 --cert-name baribari-ip --preferred-profile shortlived
sudo install -m 755 baribari-caddy /etc/letsencrypt/renewal-hooks/deploy/baribari-caddy
sudo env RENEWED_LINEAGE=/etc/letsencrypt/live/baribari-ip /etc/letsencrypt/renewal-hooks/deploy/baribari-caddy
sudo -u caddy caddy validate --config - --adapter caddyfile < Caddyfile
sudo install -m 644 Caddyfile /etc/caddy/Caddyfile
sudo systemctl reload caddy
systemctl list-timers --all snap.certbot.renew.timer
```

현재 서울 서버에는 기존 서비스 파일의 실행 경로를 바꾸는 `baribari.service.d/node22.conf`가 있습니다. 이 저장소의 서비스 파일도 같은 Node 22 경로를 사용합니다. 실제 적용값은 `systemctl show baribari -p ExecStart -p DropInPaths`로 확인합니다.

`ADMIN_KEY`는 팀 비밀 채널에만 공유합니다. 관리 도구와 시험은 환경 변수 `ADMIN_KEY`를 먼저 보고, 없으면 내 컴퓨터 `Server/.dev.vars`의 `ADMIN_KEY="값"`을 씁니다.

AWS 서버 키는 옛 Cloudflare 서버 키와 다릅니다. 이전하는 날(5절)까지는 `.dev.vars`에 옛 키를 둡니다. AWS 서버를 볼 때만 PowerShell 창에서 `$env:ADMIN_KEY="AWS 키"`를 먼저 실행합니다(그 창을 닫으면 사라집니다).

## 3. 배포 (코드를 바꿀 때마다)

내 컴퓨터의 `Server` 폴더에서 Node 22로 빌드합니다(`node -v`로 확인). 운영 업데이트 전에는 4절의 관리 상태에서 접속자가 0명인지 확인합니다.

```
npm ci
npm run build
scp -i KEY -r dist package.json package-lock.json ubuntu@54.180.225.172:/opt/baribari/
ssh -i KEY ubuntu@54.180.225.172 'export PATH=/opt/baribari-node22/bin:$PATH && cd /opt/baribari && /opt/baribari-node22/bin/npm ci --omit=dev && sudo systemctl restart baribari'
```

다시 켜면 접속한 사람은 모두 끊겼다가 게임이 저절로 다시 접속합니다.

## 4. 확인

- `https://game.playbaribari.com/`와 `https://54.180.225.172/`에서 각각 인증서 검증을 켜고 `Pocket Caravan server OK`를 확인합니다.
- `npm run admin -- 상태 --server https://game.playbaribari.com`
- 서버 기록: `journalctl -u baribari -n 30`에 "이용 제한: 동시 100명…"과 "바리바리 서버 켜짐… DynamoDB baribari"가 보입니다. 켤 때 저장소를 못 읽으면 테이블 이름·IAM 권한을 알려 주고 멈춥니다 (역할 연결, 정책의 계정 번호·버킷 이름을 다시 봅니다)
- 9종 시험은 별도 포트에 띄운 빈 시험 서버에서 실행합니다. 예를 들어 EC2의 시험용 빌드 폴더에서 `TABLE=`과 `BACKUP_BUCKET=`을 비우고, 시험 전용 `ADMIN_KEY`로 `HOST=127.0.0.1 PORT=18787 /opt/baribari-node22/bin/node dist/index.js --test-scheduled`를 실행합니다. 시험 셸에서도 같은 시험 키와 Node 22 PATH를 사용합니다.
  `npm run test:two -- ws://127.0.0.1:18787/ws`처럼 **매번 시험 주소를 지정**해 `two → safety → accounts → extras → full → games → admin → market → backup` 순서로 돌립니다. `test:backup`은 시험 저장소 전체를 복원합니다. 완료 후 시험 프로세스를 종료합니다.
- 시연·점검 계정은 `/etc/baribari.env`의 `LIMIT_EXEMPT`에 쉼표로 넣고 `sudo systemctl restart baribari`
- 처음 며칠은 CloudWatch에서 CPU(평소 20% 아래)와 `CPUCreditBalance`를 봅니다.

## 5. 데이터 옮기기 (이전하는 날)

옛 Cloudflare 서버의 데이터를 AWS로 옮기고, 옛 주소로 들어오는 옛 빌드를 다리로 새 서버에 보냅니다.
- 1번 백업부터 4번 다리 배포까지 옛 서버에서 한 플레이는 옮겨지지 않습니다. 그동안 접속하지 말라고 미리 공지합니다.
- 관리 키는 서버마다 다릅니다. 1번은 `.dev.vars`의 옛 키로 합니다. 1번이 끝나면 `.dev.vars`의 `ADMIN_KEY`를 AWS 키로 바꿉니다.

1. 옛 서버 최종 백업: `npm run admin -- 백업`. 이때 `LIVE`는 아직 Cloudflare 주소입니다.
2. 새 서버에 넣기: 먼저 `npm run admin -- 되살리기 backups/받은파일.json --똑같이 --server https://game.playbaribari.com`으로 바뀔 내용을 봅니다. 맞으면 같은 명령 끝에 `--yes`를 붙여 다시 실행합니다.
   - AWS 서버에는 시연 주소를 공유한 뒤 생긴 실제 플레이 데이터가 있습니다.
   - `--똑같이`는 백업에 없는 계정, 곧 AWS에서 새로 만든 계정도 지웁니다. 그 계정을 남기려면 `--똑같이`를 뺍니다.
   - 빼더라도 두 서버에 함께 있는 키(같은 이름의 계정, 장터)는 옛 서버 값으로 덮입니다.
   - `--yes`로 넣기 직전에 관리 도구가 지금 AWS 서버를 `backups/`에 따로 백업합니다.
3. 확인:
   - `npm run admin -- 계정 --server https://game.playbaribari.com`
   - 기존 계정으로 로그인해 봅니다.
   - 장터 가격이 그대로인지 봅니다.
4. 옛 주소 다리:
   - `Server/bridge/wrangler.jsonc`의 `MOVED_TO`를 `wss://game.playbaribari.com/ws`로 고칩니다.
   - Cloudflare에 로그인된 PC의 `Server/bridge`에서 `npm ci` → `npm run deploy`.
   - 3번 확인이 끝난 뒤에만 올립니다. 먼저 올리면 옛 빌드 사용자가 데이터를 옮기기 전의 새 서버로 넘어갑니다.
5. 주소 바꾸기:
   - `tools/admin.mjs`의 `LIVE`를 `https://game.playbaribari.com`으로 바꿉니다. 끝에 `/ws`를 붙이지 않습니다.
   - Unity `NetClient.DefaultAddress`를 `wss://game.playbaribari.com/ws`로 바꿉니다.
   - 새 Unity 빌드에는 `fix/net-address-move`가 들어 있어야 합니다. 이 브랜치가 저장된 옛 주소를 새 주소로 바꿉니다.

백업 파일에는 접속키 해시가 들어 있습니다. 깃에 올리거나 남에게 보내지 않습니다.

## 내 컴퓨터에서 시험

- `npm run dev`: 메모리 저장소로 8787에서 켭니다 (포트가 차 있으면 `PORT=8788 npm run dev`)
- `npm run build` 뒤 `node test/serve_fake_aws.mjs`: 가짜 DynamoDB·S3로 8789에서 켭니다. 운영과 같은 저장소 연결 코드를 지나므로 AWS 계정 없이 시험할 수 있습니다
- 시험은 `npm run test:market ws://127.0.0.1:8789/ws`처럼 주소를 붙여 돌립니다

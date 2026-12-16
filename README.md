<div align="center">

<img src="docs/assets/logo.png" alt="OmniStats — ícone de monitor com gráfico" width="256" height="128" />

# OmniStats

**Your PC stats, at a glance.**

Monitor de hardware em tempo real e estação de relógio e clima de mesa, construídos com ESP32 e dois displays OLED.

![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![ESP32](https://img.shields.io/badge/ESP32-Arduino-E7352C)
![Status](https://img.shields.io/badge/status-MVP%20v0.2-blue)

</div>

## Visão geral

O OmniStats nasceu da ideia de acompanhar a utilização do computador sem precisar abrir overlays ou alternar entre janelas. Ele combina um pequeno aplicativo Windows com um ESP32 que recebe as métricas por USB e as apresenta em dois displays independentes.

Além de monitorar o hardware, o dispositivo funciona como um painel de mesa com relógio e previsão do tempo. A visão de longo prazo é evoluir para um assistente físico de produtividade, com notificações e integrações com ferramentas de desenvolvimento.

## Interface

Os exemplos abaixo são ilustrativos; no dispositivo, as informações são atualizadas automaticamente.

<table>
<tr><th>Display 1 — Clock & Weather</th><th>Display 2 — Hardware</th></tr>
<tr><td><pre>
    QUA 16/12

      16:43
────────────────────
23C          Chuva
         M:29 m:20
</pre></td><td><pre>
GPU: 12%        45C
[██░░░░░░░░░░░░░░░]
CPU: 24%
[████░░░░░░░░░░░░░]
RAM: 17.2/31.9G
[█████████░░░░░░░░]
</pre></td></tr>
</table>

## Funcionalidades

- Monitoramento de CPU, GPU e RAM com atualização aproximada de um segundo.
- Temperatura da GPU quando disponibilizada pelo driver.
- Coleta de VRAM no aplicativo Windows (a interface atual prioriza CPU, GPU e RAM).
- Relógio e data sincronizados com o computador.
- Temperatura atual, condição climática e máxima/mínima do dia via Open-Meteo.
- Dois displays I2C independentes, inclusive com endereços iguais.
- Logo de inicialização por dois segundos e aviso de atualização de software nos dois OLEDs.
- Detecção de perda de comunicação e reconexão serial no aplicativo.
- Sem captura de FPS, overlays, injeção de código em jogos ou drivers próprios de monitoramento.

## Arquitetura

```mermaid
flowchart LR
    W["Windows: Win32, WMI, DXGI e D3DKMT"] --> A["OmniStats Desktop / C#"]
    M["Open-Meteo"] --> A
    A -->|"USB serial / JSON / 115200"| E["ESP32 / C++"]
    E -->|"I2C 0"| O1["OLED 1: relógio e clima"]
    E -->|"I2C 1"| O2["OLED 2: hardware"]
```

| Camada | Tecnologia |
| --- | --- |
| Aplicativo desktop | C#, .NET 10, System.IO.Ports |
| Métricas | Win32, WMI, DXGI e D3DKMT |
| Firmware | C++, Arduino Framework, ESP32 |
| Displays | Adafruit SSD1306 e Adafruit GFX |
| Comunicação | USB serial, JSON por linha |
| Clima | Open-Meteo, consulta a cada 30 minutos |

## Hardware necessário

| Componente | Quantidade |
| --- | ---: |
| ESP32 DevKit clássico (ESP32-WROOM-32) | 1 |
| OLED SSD1306 128 × 64 I2C, compatível com 3,3 V | 2 |
| Protoboard ou placa de expansão compatível | 1 |
| Jumpers | Conforme a montagem |
| Cabo USB com suporte a dados | 1 |

### Pinagem

| OLED | Display 1 (relógio) | Display 2 (hardware) |
| --- | --- | --- |
| VCC/VDD | 3V3 | 3V3 |
| GND | GND | GND |
| SDA | GPIO 21 | GPIO 18 |
| SCL/SCK | GPIO 22 | GPIO 19 |

Os dois displays compartilham alimentação de 3,3 V e GND, mas usam barramentos I2C distintos. O firmware procura os endereços 0x3C e 0x3D em cada barramento.

Desconecte o USB antes de modificar a fiação. Confirme a tensão aceita pelos displays e a continuidade dos trilhos da protoboard. Alguns OLEDs têm uma faixa amarela fixa nos primeiros 16 pixels; a interface posiciona o relógio abaixo dessa faixa.

## Instalação

### Instalador Windows (prévia)

Consulte [Releases](https://github.com/hiagopsilva/omniStats/releases) para o OmniStats-Setup.exe quando a compilação estiver disponível. O instalador x64 inclui o runtime .NET, permite configurar a porta COM, iniciar com Windows e opcionalmente gravar o firmware no ESP32 clássico de 4 MB. Feche o Arduino IDE/Monitor Serial e o OmniStats anterior. A gravação substitui o firmware existente; confirme a placa e a porta antes de prosseguir. Não é necessário instalar Arduino IDE, Python ou .NET SDK para usar o instalador. Se a porta não aparecer, instale o driver USB-serial oficial (CH340/CP210x), via Windows Update ou fabricante. O instalador não inclui drivers. No menu da bandeja, **Verificar atualizações** consulta releases (incluindo prévias), compara a versão instalada, baixa o instalador após confirmação, verifica SHA-256 e oferece abrir o instalador. Não instala silenciosamente nem grava firmware sem confirmação. A instalação é por usuário e não requer elevação por padrão.


### 1. Clonar o projeto

```bash
git clone https://github.com/hiagopsilva/omniStats.git
cd omniStats
```

### 2. Gravar o firmware

**Arduino IDE**

1. Instale o pacote ESP32 da Espressif Systems no gerenciador de placas.
2. Instale Adafruit SSD1306, Adafruit GFX Library e ArduinoJson 7.x, incluindo suas dependências.
3. Abra `firmware/arduino/OmniStats/OmniStats.ino`.
4. Selecione ESP32 Dev Module e a porta COM do dispositivo.
5. Faça o upload e feche o Monitor Serial.

**PlatformIO (alternativa)**

```bash
pio run -d firmware/esp32 -t upload
```

### 3. Executar no Windows

Instale o [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Na raiz do repositório:

```powershell
# Listar portas e adaptadores de vídeo
dotnet run --project apps/desktop -- --ports
dotnet run --project apps/desktop -- --gpus

# Testar a coleta de métricas sem o ESP32
dotnet run --project apps/desktop

# Enviar dados ao ESP32 (substitua COM9 pela sua porta)
dotnet run --project apps/desktop -- --port COM9
```

Para selecionar outro adaptador ou configurar a localização da previsão do tempo, utilize:

```powershell
dotnet run --project apps/desktop -- --port COM9 --gpu 0 --lat -23.55 --lon -46.63
```

A localização padrão é São Paulo; use coordenadas decimais com ponto. O programa precisa de internet apenas para consultar o clima. A porta serial deve estar livre. Use Ctrl+C para encerrar.

### Atualização manual do software

Para uma cópia clonada via Git, encerre o aplicativo desktop e feche o Monitor Serial antes de executar na raiz:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/update.ps1 -Port COM9
```

O script verifica se existe uma versão nova no repositório, exige uma árvore de trabalho limpa e atualiza somente por fast-forward. Durante a aplicação da atualização e compilação do desktop, os OLEDs mostram **Atualizando...**. Depois, reinicie o aplicativo normalmente. O script não grava firmware nem instala drivers; não é um atualizador automático de releases. O aviso requer o firmware compatível já gravado. Na ausência de comunicação, permanece **Aguardando PC**.

## Estrutura do projeto

```text
omniStats/
├── apps/desktop/              # Aplicativo Windows
│   ├── Program.cs             # Orquestração e serial
│   ├── Sensors.cs             # CPU, RAM e contadores GPU
│   ├── GpuNative.cs           # DXGI e temperatura da GPU
│   ├── Weather.cs             # Open-Meteo
│   └── OmniStats.csproj
├── firmware/
│   ├── arduino/OmniStats/     # Sketch para Arduino IDE
│   └── esp32/                 # Projeto PlatformIO
└── docs/protocol.md           # Contrato de comunicação
```

## Privacidade e compatibilidade

As métricas de hardware permanecem no computador e são enviadas localmente ao ESP32. O serviço meteorológico recebe as coordenadas configuradas em uma consulta HTTPS. Não há telemetria própria nem necessidade de conta no serviço para o uso pessoal previsto.

O projeto usa APIs do Windows e os drivers já instalados, sem ler memória de jogos ou instalar drivers de monitoramento próprios. Isso não constitui certificação de compatibilidade com anti-cheats ou garantia contra falsos positivos.

A disponibilidade dos sensores varia conforme a GPU, o driver e o Windows. Métricas indisponíveis são representadas por `null` e exibidas como `--`. A coleta já foi experimentada em uma AMD Radeon RX 6650 XT; outras configurações precisam de validação.

## Solução de problemas

| Sintoma | Verificação |
| --- | --- |
| ESP32 não aparece na lista de portas | Cabo USB de dados e driver USB-serial da placa (ex.: CH340 ou CP210x) |
| OLED apagado | Alimentação, pinagem, solda e endereço I2C |
| Aguardando PC | Porta COM correta e aplicativo em execução; feche o Monitor Serial |
| Clima indisponível | Internet, localização e disponibilidade da API |
| Métrica ausente | Compatibilidade do driver/contador; a primeira leitura de CPU pode ser nula |

## Roadmap

- [x] Coleta de métricas do Windows
- [x] Comunicação serial com ESP32
- [x] Interface para dois OLEDs
- [x] Relógio e previsão do tempo
- [ ] Validar instalador Windows, inicialização automática e atualização de firmware em hardware real
- [ ] Suporte a displays maiores e personalização de layout
- [ ] Case compacta
- [ ] Painel de alertas e notificações
- [ ] Integração com tarefas, hábitos, metas e compromissos
- [ ] Status de builds, deploys e agentes de IA

### Visão futura — OmniDesk

Evoluir o monitor para um assistente pessoal de mesa, com informações relevantes ao longo do dia e integração com sistemas de produtividade. Essa etapa é uma proposta, não uma funcionalidade disponível nesta versão.

## Contribuindo

Issues e pull requests são bem-vindos. Ao reportar um problema, informe o modelo do ESP32, controlador do display, versão do Windows e GPU, sem incluir dados pessoais ou credenciais.

## Créditos

Desenvolvido por [Hiago](https://github.com/hiagopsilva). Dados meteorológicos fornecidos pelo [Open-Meteo](https://open-meteo.com/).

A licença de distribuição do código ainda será definida; a visibilidade pública do repositório não equivale a uma licença de software livre.

---

<div align="center">Built with C#, ESP32 and curiosity.</div>

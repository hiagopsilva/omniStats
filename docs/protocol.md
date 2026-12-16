# Protocolo v1

USB serial, 115200 baud, 8N1, sem controle de fluxo. Um JSON UTF-8 por linha, terminado por LF (\n), máximo 511 bytes antes do LF. O firmware ignora linhas inválidas ou maiores que o limite. Após 5 segundos sem quadro válido, mostra estado desconectado. Não há comandos enviados ao PC.

Exemplo ilustrativo:

```json
{"version":1,"time":"14:25","date":"16/12","cpu":42,"gpu":98,"gpuTemp":68,"ramUsed":18.5,"ramTotal":32,"vramUsed":6.4,"vramTotal":16,"weatherTemp":23,"weatherMax":29,"weatherMin":20,"weatherCode":55,"weekday":"QUA"}
```

- version: versão inteira, atualmente 1.
- time, date: hora local (HH:mm), data local (dd/MM).
- cpu, gpu: utilização em porcentagem (0–100), ou null.
- gpuTemp: temperatura em graus Celsius, ou null.
- ramUsed, ramTotal, vramUsed, vramTotal: GiB, ou null.
- weekday: dia abreviado em português.
- weatherTemp, weatherMax, weatherMin: graus Celsius, ou null.
- weatherCode: código WMO, ou null.

A amostragem é feita com aproximadamente um segundo de intervalo, mais o tempo de coleta. O ESP32 redesenha a cada quadro válido; dados não são fabricados quando indisponíveis. O clima é atualizado a cada 30 minutos em condições normais.

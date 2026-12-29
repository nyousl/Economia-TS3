# BankruptSim — banco, contas e família para The Sims 3

Mod de script para **The Sims 3 1.67**. Versão **1.49.5**.

No jogo original, a casa inteira divide um único dinheiro, chega uma conta por semana e quase nada mais acontece. Com o
BankruptSim, **cada Sim tem o próprio dinheiro**, a casa recebe contas separadas, o governo cobra impostos e paga benefícios,
os filhos ganham mesada, pais separados pagam pensão, e quem não paga o que deve recebe a visita do Repoman ou da polícia.

| Em números | |
|---|---|
| Contas da casa | 9 por semana |
| Moodlets próprios | 46 |
| Opções que você pode mudar dentro do jogo | 152 |
| Idiomas | português e inglês (nos outros idiomas do jogo, os textos aparecem em inglês) |

> **Testado:** o mod inteiro foi testado no jogo, até a versão 1.49.4. A 1.49.5 só corrigiu textos.
> Mesmo assim, como em qualquer mod, **faça uma cópia do seu save antes de instalar**.

**Neste repositório fica só o código-fonte do mod.** O arquivo pronto para jogar (`Economia.package`) é distribuído à parte.

---

## Sumário

**Para começar**
1. [O que o mod faz, em resumo](#o-que-o-mod-faz-em-resumo)
2. [Instalar, atualizar e remover](#instalar-atualizar-e-remover)
3. [Primeiros passos](#primeiros-passos)
4. [Onde clicar](#onde-clicar)

**Dinheiro**

5. [De quem é cada dinheiro](#de-quem-é-cada-dinheiro)
6. [Salário e impostos](#salário-e-impostos)
7. [Contas da casa](#contas-da-casa)
8. [Benefícios e cofre do governo](#benefícios-e-cofre-do-governo)
9. [Empréstimos do banco](#empréstimos-do-banco)
10. [Dívidas entre Sims](#dívidas-entre-sims)
11. [Conta conjunta, doações e transporte](#conta-conjunta-doações-e-transporte)

**Família**

12. [Mesada e tarefas](#mesada-e-tarefas)
13. [Cofrinho escondido](#cofrinho-escondido)
14. [Educação e castigos](#educação-e-castigos)
15. [Separação e pensão alimentícia](#separação-e-pensão-alimentícia)
16. [Pensão dos filhos](#pensão-dos-filhos)
17. [Visitas do pai ou da mãe](#visitas-do-pai-ou-da-mãe)
18. [Dias fora de casa](#dias-fora-de-casa)
19. [Luta pela guarda](#luta-pela-guarda)
20. [Babá recorrente](#babá-recorrente)
21. [Chave da casa, ajuda e outras interações](#chave-da-casa-ajuda-e-outras-interações)

**Consulta**

22. [As janelas do mod](#as-janelas-do-mod)
23. [As outras famílias da cidade](#as-outras-famílias-da-cidade)
24. [Calendário: o que acontece e quando](#calendário-o-que-acontece-e-quando)
25. [Moodlets](#moodlets)
26. [Configurações: todas as opções](#configurações-todas-as-opções)
27. [Usar com outros mods](#usar-com-outros-mods)
28. [Problemas comuns](#problemas-comuns)
29. [Limitações](#limitações)
30. [O código](#o-código)
31. [Créditos e licença](#créditos-e-licença)

---

## O que o mod faz, em resumo

| Assunto | O que muda no jogo |
|---|---|
| **Dinheiro** | Cada Sim tem o próprio saldo, e a casa tem um fundo da família |
| **Salário** | Paga imposto e é dividido entre o Sim e a família |
| **Contas** | Água, energia, celular, internet, telefone fixo, TV, gás, IPTU e IPVA, com multa e juros por atraso |
| **Governo** | Recebe os impostos num cofre e paga aposentadoria, auxílio-desemprego e outros benefícios |
| **Banco** | Empréstimos com parcelas, conta conjunta, cofrinho que rende, doações e extrato |
| **Entre Sims** | Emprestar, pedir emprestado e cobrar dinheiro, com risco de calote |
| **Filhos** | Mesada, tarefas de casa, castigos e cofrinho escondido |
| **Pais separados** | Pensão, visitas, dias na outra casa, disputa pela guarda e prisão de quem não paga |
| **Casa** | Babá recorrente, chave da casa e ajuda para consertar e limpar |
| **Cidade** | As outras famílias também trabalham, recebem salário, pagam contas e impostos |

---

## Instalar, atualizar e remover

**Você precisa de:**
- The Sims 3 na versão **1.67**;
- **Mono Patcher** instalado. É ele que carrega o mod: sem ele, nada aparece.

**Instalar:**
1. Feche o jogo.
2. Copie `Economia.package` para `Documentos\Electronic Arts\The Sims 3\Mods\Packages\`.
3. Apague o arquivo `scriptCache.package`, que fica em `Documentos\Electronic Arts\The Sims 3\`. O jogo cria outro sozinho.
4. Abra o jogo e carregue o save. Deve aparecer o aviso *"BankruptSim 1.49.5 ativa..."*.

**Atualizar:** com o jogo fechado, troque o `Economia.package` pelo novo e apague o `scriptCache.package` de novo. Deixe só um
`Economia.package` na pasta Mods: dois ao mesmo tempo dão problema.

**Remover:** com o jogo fechado, apague o `Economia.package`. O dinheiro continua no jogo e volta a ser só o fundo da família.

**Bom saber:**
- O arquivo se chama `Economia.package` porque esse foi o primeiro nome do mod. O nome não mudou para não quebrar saves antigos.
- O mod **não cria arquivos nem logs** no computador: tudo o que ele guarda fica dentro do save.
- Ele **não substitui nenhum método do jogo** (não é "core mod").

---

## Primeiros passos

1. **Veja o dinheiro.** No canto da tela aparece o saldo **do Sim que você está jogando**. No começo ele pode ser zero, porque o
   dinheiro que já existia fica no fundo da família. Passe o mouse em cima para ver os valores.
2. **Passe dinheiro para o Sim, se quiser.** No computador ou no celular: **BankruptSim › Abrir o banco › Minha conta › Da
   família...**.
3. **Espere o primeiro salário.** Parte dele vai para o Sim, parte para a família e parte vira imposto.
4. **Espere a segunda-feira.** É o dia em que as contas chegam. Pague clicando na **caixa de correio › Contas e impostos**.
5. **Ajuste do seu jeito.** Em **BankruptSim › Configurações...** você muda os valores ou desliga o que não quiser.

> **Benefícios demoram a começar.** Eles saem do cofre do governo, que começa vazio e só enche quando a cidade paga impostos.

---

## Onde clicar

| Onde | Menu | Para quê |
|---|---|---|
| **Computador** | **BankruptSim** | Abrir o banco, Central financeira e Configurações. Para o banco e a Central, o Sim senta e usa o computador |
| **Celular** | **BankruptSim** | As mesmas opções, sem sentar |
| **Celular ou telefone fixo** | **Ligar para Sim...** | Pedir pensão, mandar o filho passar uns dias fora, buscar o filho e pedir ajuda em casa |
| **Celular ou telefone fixo** | **Serviços...** | Contratar ou cancelar a babá recorrente |
| **Caixa de correio** | **Contas e impostos** | Pagar contas, pensões, mesada, dívidas e parcelas |
| **Outro Sim** | **Mesada**, **Pedir algo**, **Educação**, **Chave da casa**, **Ensinar habilidade...** | Tudo o que se faz conversando |
| **Cama da criança, guarda-roupa ou cômoda** | Opções do cofrinho | Abrir, esconder ou guardar dinheiro no cofrinho |
| **Prefeitura** (das 9h às 18h) | **BankruptSim** | Ação de pensão, recurso e luta pela guarda |
| **Console** (Ctrl+Shift+C) | `economia` | Mostra a versão do mod e os saldos |

O jogo **pausa** enquanto uma janela do mod está aberta e volta à velocidade de antes quando ela fecha.

---

## De quem é cada dinheiro

O jogo só conhece um valor: o dinheiro da família. O mod anota **de quem é cada parte** desse valor:

```
dinheiro do jogo = saldo de cada Sim + cofrinhos + contas conjuntas + fundo da família
```

| Parte | O que é | Quem usa |
|---|---|---|
| **Saldo do Sim** | O dinheiro pessoal de cada um | O próprio Sim |
| **Cofrinho** | Dinheiro guardado, que rende | O dono |
| **Conta conjunta** | Dinheiro de dois adultos da casa | Os dois titulares |
| **Fundo da família** | O que sobra, de uso comum | A casa toda |

**Exemplo:** o jogo mostra §10.000. O Dustin tem §1.500 de saldo e §500 no cofrinho, e a Ana tem §2.000 de saldo. O fundo da
família é o resto: **§6.000**.

**Regras que valem sempre:**
- Mudar dinheiro de dono dentro de casa não cria nem apaga dinheiro.
- Em **compras no modo vivo**, sai primeiro do saldo do Sim que você está jogando. Se faltar, o resto sai do fundo da família.
- O **canto da tela** mostra o saldo do Sim. No **modo construção**, mostra o fundo da família. Dá para desligar em
  Configurações › Geral.
- Se o Sim **muda de casa**, o saldo vai junto, até o limite do dinheiro que a nova família tem. Se ele **morre**, o saldo volta
  para o fundo da família, como herança.

---

## Salário e impostos

### O caminho do salário
1. O jogo paga o salário.
2. O mod desconta **10% de imposto de renda**, que vai para o cofre do governo.
3. O resto é dividido: **50% para o Sim** e **50% para o fundo da família**.

**Exemplo com §1.000 de salário:**

| Parte | Valor |
|---|---|
| Imposto de renda | §100 |
| Saldo do Sim | §450 |
| Fundo da família | §450 |

- Bônus e férias seguem a mesma divisão do salário.
- Vendas, direitos autorais e recompensas também pagam o imposto. A divisão deles tem uma opção separada, que também vem em 50%.
- A **aposentadoria do jogo** vai inteira para o Sim.
- Se preferir, use um **valor fixo por pagamento** para o Sim, em vez de porcentagem.

### Imposto sobre patrimônio
Cobrado a cada **7 dias**, só de quem tem bastante dinheiro guardado. Funciona por faixas: cada pedaço paga a sua taxa.

| Dinheiro total da família | Taxa sobre esse pedaço |
|---|---|
| Até §20.000 | Isento |
| De §20.000 a §100.000 | 0,5% |
| Acima de §100.000 | 1,5% |

**Exemplo com §150.000:** os primeiros §20.000 não pagam. Os §80.000 seguintes pagam §400, e os últimos §50.000 pagam §750. Total:
**§1.150**. O valor sai na mesma proporção do fundo da família, dos saldos e dos cofrinhos.

### Imposto sobre lucro de propriedades
Quando você recolhe o dinheiro de uma propriedade ou sociedade, **15%** vão para o cofre do governo. Um aviso mostra o lucro, o
imposto e quanto ficou.

---

## Contas da casa

As contas chegam toda **segunda-feira**. Cada uma só é cobrada se fizer sentido para a casa.

| Conta | Valor padrão | Quando é cobrada |
|---|---|---|
| **Água** | §40 + §15 por morador | Sempre |
| **Energia** | §60 + §20 por morador | Sempre |
| **Telefone celular** | §25 por morador | Sempre |
| **Internet** | §150 | Se houver computador na casa |
| **Telefone fixo** | §150 | Se houver telefone na casa |
| **Assinatura de TV** | §200 | Se houver televisão |
| **Gás encanado** | §90 | Se houver fogão ou churrasqueira |
| **IPTU** | 0,5% do valor do lote | Sempre |
| **IPVA** | §250 por veículo | Carro, moto, barco ou carro voador, no lote ou nos inventários. Bicicleta e vassoura não pagam |

**Família com mais dinheiro paga mais.** A cada §10.000 que a família tem, as contas de serviço sobem 5%, até no máximo o dobro. IPTU
e IPVA não entram nesse aumento.

**Exemplo:** família de 4 Sims, com §12.000, um carro, um lote de §60.000 e todos os aparelhos da lista:

| Conta | Valor |
|---|---|
| Água | §105 |
| Energia | §147 |
| Telefone celular | §105 |
| Internet | §157 |
| Telefone fixo | §157 |
| TV | §210 |
| Gás | §94 |
| IPTU | §300 |
| IPVA | §250 |
| **Total da semana** | **§1.525** |

### Como pagar
- **No correio:** clique na caixa e escolha **Pagar todas as contas e impostos** ou **Pagar uma conta**. O Sim vai até a caixa, faz
  a animação do jogo, e o pagamento acontece no fim.
- **Na Central financeira:** aba **A pagar**, pelo computador ou pelo celular.
- **Com a conta conjunta:** no correio, **Pagar com a conta conjunta**.
- **Sozinho:** ligue **Configurações › Automático › Pagar contas e impostos**.

### Se você não pagar
1. Depois de **3 dias**, a conta está atrasada: soma **10% de multa** e mais **1% por dia**.
2. Se a conta veio pelo carteiro, que é o padrão, **o Repoman do jogo vem** e leva objetos da casa para cobrir a dívida.
3. Se a conta não está no correio (carteiro desligado ou casa sem caixa), o mod tenta **debitar sozinho com 7 dias de atraso**. Com
   10 dias, ela vira dívida ativa e o Repoman vem.

Quem tem conta vencida fica com o moodlet **Endividado**. Com três ou mais contas abertas, a casa fica **Preocupada com as contas**.

Enquanto as contas do mod estão ligadas, a **conta semanal do próprio jogo fica desligada**, para você não pagar duas vezes.

---

## Benefícios e cofre do governo

O **cofre do governo** é onde caem os impostos de toda a cidade. Dele saem os benefícios e o rendimento dos cofrinhos.

A cada **7 dias**, quem tem direito recebe:

| Benefício | Valor | Quem recebe |
|---|---|---|
| **Aposentadoria** | §300 | Cada idoso que ainda não recebe a aposentadoria do jogo |
| **Pai ou mãe solo** | §150 por filho | Casa com um só adulto e com filhos. Filho que já recebe pensão não conta |
| **Auxílio-desemprego** | §200 | Cada adulto sem emprego que não seja idoso |
| **Baixa renda** | §250 por família | Família com menos de §3.000 no total |

**Se o cofre não tiver dinheiro, o benefício vem menor ou não vem.** Isso evita que o mod invente dinheiro. Para receber sempre,
desligue **Configurações › Benefícios › Pagar só com dinheiro do cofre**.

**Fundador** é um título do mod. Quem tem o título pode **sacar do cofre para obras públicas**, e o dinheiro vai para o saldo dele.
Dê ou tire o título em **Banco › Cofre do governo**.

---

## Empréstimos do banco

Peça em **Banco › Empréstimos**. Só jovens adultos ou mais velhos podem pedir, e cada Sim pode ter até **3** ao mesmo tempo.

| Tipo | Limite | Juros por parcela | Parcelas |
|---|---|---|---|
| **Pessoal** | §20.000 | 3,0% | 10 |
| **Veículo** | §50.000 | 2,0% | 20 |
| **Imóvel** | §200.000 | 1,0% | 40 |

**Como fica na prática:**

| Você pede | Total a pagar | Parcela a cada 7 dias |
|---|---|---|
| §5.000 pessoal | §6.500 | 10 de §650 |
| §20.000 para veículo | §28.000 | 20 de §1.400 |
| §100.000 para imóvel | §140.000 | 40 de §3.500 |

- O mod mostra a **simulação** antes de você confirmar, e o dinheiro cai no saldo do Sim.
- As parcelas são **cobradas sozinhas**. Na véspera chega um lembrete.
- Sem dinheiro no dia, há **multa de 5%** da parcela e nova tentativa no dia seguinte.
- **Quitar antes compensa:** você não paga os juros das parcelas que ainda não venceram. No exemplo dos §5.000, depois de 4 parcelas
  faltam §3.900, mas quitar custa **§3.150**.
- Quem tem um empréstimo com 3 atrasos ou mais não consegue outro.

---

## Dívidas entre Sims

Clique em outro Sim e abra **Pedir algo**. Os dois conversam, e a pergunta aparece no fim da conversa.

| Opção | O que acontece |
|---|---|
| **Emprestar dinheiro** | Você entrega agora, e o outro devolve em até 3 parcelas diárias, sem juros |
| **Pedir dinheiro emprestado** | O contrário: você recebe agora e devolve |
| **Cobrar dinheiro** | Você pede um valor. Quem aceita paga na hora com o saldo dele e, se faltar, com o fundo da família dele |

- Se quem aceitou não tem tudo, paga o que tem. **O resto é cobrado todo dia** até quitar.
- Sims que você não joga decidem sozinhos: há **8% de chance de recusar**.
- Se ele já te devia e se nega a pagar, é **calote**: você pode **brigar**, **chamar a polícia** (ela leva o Sim para casa) ou deixar
  para lá. A dívida continua valendo.
- Só existe uma dívida por vez na mesma direção entre os mesmos dois Sims.

---

## Conta conjunta, doações e transporte

### Conta conjunta
Para dois adultos da mesma casa, em **Banco › Conta conjunta**.
- Escolha com quem abrir e que parte do seu salário vai para ela.
- Os dois podem depositar e sacar.
- Ela pode pagar as contas da casa pelo correio.
- Ao encerrar, ou se o casal se separa, o saldo é dividido entre os dois.

### Doações
- **Você doa:** em **Banco › Doar**, escolha uma família e o valor. Sai do seu saldo e, se faltar, do fundo da família.
- **Você recebe:** a cada **28 dias** há **30% de chance** de outra família doar **§500 para cada morador** da sua casa. O dinheiro sai
  de verdade de uma família que tem para dar.

### Transporte
| Transporte | Preço para adulto |
|---|---|
| Táxi | §20 |
| Metrô | §15 |
| Hovertáxi (futuro) | §20 |
| Trem do futuro | §15 |

Criança e idoso pagam **50%**, e adolescente paga **70%**. Sem dinheiro na hora, a viagem vira uma conta chamada **Transporte**. A
**Central financeira › Transporte** mostra as viagens dos últimos 7 dias.

---

## Mesada e tarefas

Vale para **crianças**, **adolescentes** e adultos com o traço **Infantil**.

### Como começar
| Quem faz | Onde | O que acontece |
|---|---|---|
| O filho pede | Clicar no pai ou na mãe › **Mesada › Pedir mesada** | Se aceitar, o adulto escolhe o valor. Se recusar, os dois jogam **pedra, papel e tesoura** |
| O filho pede por tarefa | **Mesada › Pedir dinheiro por tarefas feitas** | Igual, mas ele ganha por tarefa (§50 no padrão) |
| O adulto dá | Clicar no filho › **Mesada › Dar mesada** | Começa com §100 |

Na disputa, o filho tem **30% de chance** de ganhar. Recusado, ele espera **7 dias** para pedir de novo.

### As tarefas
- lição de casa (só criança e adolescente);
- lavar louça;
- regar plantas;
- arrumar a cama;
- levar o lixo (vem **desligada**).

**Às 17h, os filhos vão sozinhos fazer as tarefas que faltam.** Para ver o que falta, clique no filho: **Tarefas que faltam**.

### O pagamento
- A mesada é paga a cada **7 dias**.
- Cada dia sem fazer todas as tarefas desconta **25%** do valor.
- Com **3 dias seguidos** sem fazer, a mesada é **cortada**.
- Quem ganha por tarefa recebe tudo junto, no dia da mesada.
- **O dinheiro vai inteiro para o cofrinho do filho.**

**Exemplo:** mesada de §100 e um dia sem tarefas na semana: o filho recebe **§75**. Com dois dias não seguidos, recebe **§50**.

### Para acabar com a mesada
- Se o **filho** abre mão, a relação com o adulto sobe 15 pontos e os dois ganham moodlets bons.
- Se o **adulto** corta, há uma bronca e a relação desce 10 pontos.

---

## Cofrinho escondido

É onde o Sim guarda dinheiro separado do saldo. Ele rende **2% por semana**, pagos pelo cofre do governo (se houver dinheiro lá).

| Idade | Onde fica | Como usar |
|---|---|---|
| **Criança** | Embaixo da cama dela | Defina a cama como dela (opção do próprio jogo) e clique nela com a criança: **Abrir o cofrinho**. Ela procura embaixo da cama e você escolhe quanto tirar |
| **Adolescente em diante** | Num guarda-roupa ou cômoda | Clique e escolha **Esconder cofrinho aqui**. Depois aparecem **Abrir o cofrinho** (tirar) e **Guardar no cofrinho...** (colocar) |

- **Só o dono** vê e usa o próprio cofrinho pelo móvel.
- Para mudar de lugar, use **Esconder cofrinho aqui** em outro móvel. O dinheiro vai junto.
- No aniversário, o dinheiro continua guardado: a criança que vira adolescente só passa a usar o guarda-roupa.
- Também dá para guardar e tirar pelo **Banco › Minha conta**.
- A animação da cama é do **Sobrenatural**. Sem a expansão, ou em beliche de cima, cama alta e barraca, a criança só chega perto.

---

## Educação e castigos

Clique no filho que mora com você e abra **Educação**. Quem manda é o pai, a mãe ou o cuidador escolhido.

| Opção | O que faz |
|---|---|
| **Repreender** | Bronca, com a animação do jogo |
| **Cantinho do castigo** | Bronca e depois o castigo |
| **Ficar de molho** | Não pode sair de casa |
| **Banir objeto** | Fica proibido de usar um objeto de diversão |
| **Mandar limpar a casa** | O Sim arruma até 8 coisas sujas, quebradas ou fora do lugar |
| **Mandar fazer a lição de casa** | O filho vai fazer o dever |
| **Escolher como cuidador** | Um filho sem pais em casa, ou um adulto Infantil, escolhe quem cuida dele |

### Ensinar habilidade...
Um Sim com habilidade **nível 5 ou mais** ensina outro que saiba menos. Enquanto conversam, o aluno aprende: sobe um nível em
aproximadamente 1h20 do jogo. A aula dura até **3 horas** e o aluno não passa do nível de quem ensina.

---

## Separação e pensão alimentícia

Quando um casal casado se separa:
1. Quem tem **mais saldo pessoal** entrega **20%** dele ao outro.
2. Essa mesma pessoa passa a pagar **§150 por semana**, por **8 semanas**.
3. Se havia conta conjunta, ela é encerrada e dividida.

Esta pensão é para o **ex**. A dos **filhos** é outra, explicada a seguir.

---

## Pensão dos filhos

Vale quando o pai ou a mãe **não mora na mesma casa** que o filho, de recém-nascido a adolescente. Quem mora fora paga a quem cuida,
até o filho virar **jovem adulto**.

### Quanto é
O mod calcula entre **§100 e §1.000 por semana**, pelo salário e pelo dinheiro da família de quem paga.

**Exemplo:** quem ganha §2.000 por semana e tem §8.000 em casa paga **§700**.

- Esse valor é pelo **primeiro filho** de cada família. Cada filho a mais na mesma casa soma **§50**.
- O máximo é **§1.500 por semana** para cada família.
- Quem não tem o valor inteiro paga aos poucos: o que tem agora e o resto nos dias seguintes.

### Se o seu Sim cuida do filho
1. Clique no outro pai ou mãe: **Pedir algo › Pedir pensão dos filhos**. Por telefone: **Ligar para Sim...**.
2. Ele aceita ou recusa na hora. A chance normal é de **65%** e muda com a personalidade:

   | Aceita mais | Aceita menos |
   |---|---|
   | Bom, ligado à família, carinhoso | Maligno, maldoso, com medo de compromisso, cleptomaníaco, mão de vaca, ranzinza |

3. **Aceitou:** o dinheiro cai toda semana.
4. **Recusou:** vá à **prefeitura**, das 9h às 18h: **BankruptSim › Entrar com ação de pensão**. Depois de 2 horas, a justiça obriga
   o pagamento.

### Se o seu Sim é quem paga
1. Toda semana chega um aviso, e você tem **3 dias** para pagar no **correio** ou na **Central financeira**.
2. Se não pagar, **ele é preso**: a polícia vai até o lote, dá voz de prisão e o leva para a delegacia. Ele fica preso 2 horas.
3. Se não houver policial disponível, o Sim vai sozinho à delegacia.

Para não esquecer, ligue **Configurações › Automático › Pagar pensão dos filhos**.

### Recorrer do valor
Quem paga ou quem recebe pode ir à prefeitura pedir para **baixar** ou **aumentar**. O juiz refaz a conta com o salário e o dinheiro
de hoje e só aceita se o novo valor for mesmo menor ou maior. Dá para pedir uma vez a cada 7 dias.

### Quando termina
Quando o filho vira jovem adulto, quando um dos dois morre, ou quando quem paga passa a morar com o filho.

---

## Visitas do pai ou da mãe

Todo dia, às **16h**, há **20% de chance** de o pai ou a mãe que paga a pensão vir ver o filho. Depois de uma visita, são **3 dias de
folga**.

**Como é a visita:**
1. Chega o aviso de que ele está vindo. Só vem se estiver de folga e se o filho estiver em casa.
2. Ele toca a **campainha** e espera você convidar. Se a casa não tem campainha, aparece a pergunta **"Deixar entrar?"**. Quem tem a
   chave da casa entra direto.
3. Fica cerca de **2 horas** com o filho: troca fralda, dá mamadeira ou comida, põe no berço, ajuda no dever e brinca.
4. Entre um contato e outro, **o bebê descansa 45 minutos**. Nesse tempo, só é atendido se tiver fome, fralda suja ou sono. Com criança
   maior e adolescente, a folga é de 15 minutos.
5. Se o filho dorme, ele não acorda ninguém: arruma a casa.
6. Vai embora sozinho. A relação sobe, e o filho ganha o moodlet **Tempo juntos**.

**Quem pode cuidar do bebê por conta própria:** quem mora na casa, o pai, a mãe, a babá e os serviços do jogo que precisam, como
mordomo e bombeiro. **Amigos e vizinhos não pegam o seu bebê sozinhos.** O que você mandar fazer continua valendo.

---

## Dias fora de casa

No telefone, em **Ligar para Sim...**:
- **Mandar passar uns dias com o pai ou mãe:** você escolhe de **3 a 6 dias**, de recém-nascido a adolescente.
- **Buscar filho na casa do pai ou mãe:** traz o filho de volta antes.

O outro pai ou mãe vem buscar quando estiver de folga, e o bebê vai no cesto. Na volta, o bebê entra na família assim que ele pisa no
seu lote. Precisa ficar pelo menos um adulto em casa. Enquanto o filho está fora, a **Central financeira › Resumo** mostra com quem ele
está e quando volta.

---

## Luta pela guarda

Na **prefeitura**, das 9h às 18h: **BankruptSim › Lutar pela guarda**. Vale para um filho que mora com você ou com o outro pai ou mãe,
desde que os dois morem em casas diferentes.

No fórum aparecem **3 situações**, na mesma janela das escolhas do emprego. Cada uma tem uma resposta boa e uma ruim. O juiz começa com
50% de chance para cada lado e vai somando:

| O que conta | Peso |
|---|---|
| Cada resposta boa ou ruim | 12 pontos a favor ou contra |
| Quem o filho gosta mais | Até 10 pontos |
| Pensão atrasada | 15 pontos contra quem deve |
| Ter mais dinheiro que o outro | 5 pontos |
| Ter salário | 5 pontos |
| O filho já morar com você | 5 pontos |

A chance final fica sempre entre **5% e 95%**. Quem ganha fica com o filho, e quem perde paga a pensão. Se o filho tiver que mudar de
casa, o outro pai ou mãe busca ou traz. Uma nova disputa pelo mesmo filho só depois de **7 dias**.

---

## Babá recorrente

No telefone: **Serviços... › Contratar babá recorrente**. Aparece se há bebê ou criança pequena na família.

| Situação | O que acontece |
|---|---|
| Todos saem e o bebê fica em casa | A babá vem sozinha, **sem perguntar** |
| Você sai com o bebê | Ela não é chamada |
| O adulto vai trabalhar e deixa o bebê em outro lote | O bebê vai para casa e a babá vem, sem perguntar |
| Ela veio, mas não há nenhum filho em casa | Vai embora em 10 minutos do jogo, **sem cobrar** |

Cada vinda custa o preço normal da babá do jogo (§75). Para parar, use **Cancelar babá recorrente** no mesmo lugar.

---

## Chave da casa, ajuda e outras interações

### Chave da casa
Clique num amigo, num interesse romântico ou no pai ou mãe dos seus filhos, que more em outra casa: **Chave da casa › Dar a chave da
casa**. Nas visitas, ele entra direto. **Pedir a chave de volta** desfaz.

### Pedir ajuda em casa
No telefone, em **Ligar para Sim... › Pedir ajuda em casa**. Vale para o pai ou mãe dos seus filhos ou um namorado que more em outra
casa, desde que vocês se deem bem. Se estiver de folga (das 7h às 21h), ele vem, conserta, limpa e vai embora. Uma vez por dia cada um.

### Consertar objetos quebrados
Em **Pedir algo**, quando há algo quebrado e o outro Sim está no seu lote. Quem é da casa, amigo ou namorado aceita. Quem não gosta de
você recusa. Os outros aceitam metade das vezes.

### Implorar para vocês voltarem
A criança ou o adolescente pede aos pais separados que voltem. **Cada um decide sozinho**, sem perguntar a você: numa relação neutra, a
chance é de 50% para cada um, e vai de 10% a 90% conforme se gostam. Se os dois perdoam, **voltam a namorar**. Se um já tem outro par,
não dá. Uma vez a cada 3 dias.

### Lutar contra
Só por diversão: dois Sims jogam pedra, papel e tesoura, com 50% de chance para cada um. Não mexe em dinheiro.

---

## As janelas do mod

O **Banco** serve para **fazer** coisas. A **Central financeira** serve para **ver** tudo e pagar.

As duas funcionam igual: abas à esquerda, tabela à direita e botões embaixo. Clique primeiro numa **linha da tabela** e depois no
**botão**. Clique no título de uma coluna para ordenar.

### Banco

| Aba | O que tem |
|---|---|
| **Minha conta** | Saldo, fundo da família e cofrinho. Passar dinheiro para a família ou pegar dela, guardar e tirar do cofrinho |
| **Empréstimos** | Pedir, pagar parcela e quitar |
| **Mesada** | Mudar valor, mudar o pagamento por tarefa, parar e ver as tarefas de hoje |
| **Conta conjunta** | Criar, depositar, sacar, mudar a parte do salário e encerrar |
| **Doar** | Escolher uma família e doar |
| **Extrato** | Tudo o que entrou e saiu, com filtros: Tudo, Entradas, Saídas e Dentro de casa |
| **Cofre do governo** | Saldo do cofre, título de Fundador e saque para obra pública |

### Central financeira

| Aba | O que tem |
|---|---|
| **Resumo** | Dinheiro da casa inteira e filhos que estão fora |
| **A pagar** | Contas, parcelas, dívidas, pensões e mesadas vencidas, com botão de pagar |
| **Extrato** | O mesmo do Banco |
| **Pensões** | Quem paga, quem recebe e a situação |
| **Empréstimos e dívidas** | O que cada Sim deve e tem a receber |
| **Histórico de contas** | Contas já emitidas |
| **Próximas contas** | Previsão de cada conta, próximo benefício e o que está no automático |
| **Transporte** | Viagens dos últimos 7 dias |

O **extrato** guarda **7 dias** (de 1 a 60, nas Configurações), com no máximo 500 linhas somando todas as famílias. As da família que
você joga são as últimas a sair.

### Caixa de correio: Contas e impostos
- Pagar todas as contas, ou uma de cada vez.
- **Ver contas em aberto:** mostra a previsão de cada conta, que cresce dia a dia até a segunda-feira.
- Abrir a Central financeira.
- Pagar parcela de empréstimo.
- Pagar com a conta conjunta.
- Ver dívidas entre Sims.
- Pagar pensão, mesada, dívidas e pensão alimentícia, quando algo venceu e o pagamento é manual.

Só aparecem as opções que fazem sentido para o Sim naquele momento.

---

## As outras famílias da cidade

Com **Incluir famílias não jogadas** ligado, que é o padrão, a cidade inteira participa.

**Trabalho.** No jogo original, os Sims que você não joga quase nunca recebem salário. Com o mod, no fim de cada expediente eles:
- recebem o salário do dia;
- ganham desempenho, mais ou menos conforme os traços;
- são promovidos pelas regras do próprio jogo.

**Contas e impostos.** As contas delas chegam no mesmo dia e são pagas sozinhas, sem multa e **sem Repoman**. O dinheiro vai para o cofre
do governo. Se faltar, o resto é pago nos dias seguintes.

**Benefícios.** Elas também recebem, se tiverem direito.

Os avisos dessas famílias não aparecem na sua tela. Se você passar a jogar com uma delas, o que ela devia vira uma conta com prazo novo.

---

## Calendário: o que acontece e quando

| Quando | O que acontece |
|---|---|
| **Quando o Sim recebe** | Imposto de renda e divisão do salário |
| **Uma vez por dia, na virada** | Multas, juros, parcelas, dívidas entre Sims, mesadas e pensões que venceram |
| **Todo dia, às 16h** | Sorteio da visita do pai ou da mãe |
| **Todo dia, às 17h** | Filhos fazem sozinhos as tarefas que faltam |
| **Segunda-feira** | Chegam as contas da casa |
| **A cada 7 dias** | Benefícios, imposto sobre patrimônio, mesada, pensões, parcelas e rendimento do cofrinho |
| **A cada 28 dias** | Sorteio da doação de outra família |
| **Das 9h às 18h** | Prefeitura aberta para pensão, recurso e guarda |

Quase todos esses prazos podem ser mudados nas Configurações.

---

## Moodlets

O mod tem **46 moodlets próprios**. Bebês e crianças pequenas não recebem nenhum. Para desligar todos: **Configurações › Avisos ›
Moodlets do mod**.

### Bons

| Moodlet | Humor | Dura | Quando aparece |
|---|---|---|---|
| **Guarda conquistada** | +30 | 24 h | Ganha a guarda |
| **Livre de dívidas** | +25 | 12 h | Quita o último empréstimo |
| **Contas em dia** | +20 | 8 h | Paga a última conta em aberto |
| **Ajuda inesperada** | +20 | 8 h | A casa recebe uma doação |
| **Justiça feita** | +20 | 12 h | Ganha a ação de pensão |
| **Visita a caminho** | +20 | 6 h | O pai ou a mãe vem visitar |
| **Tempo juntos** | +20 | 12 h | Fim da visita |
| **Filho em casa** | +20 | 12 h | O filho voltou |
| **Dias com meu filho** | +20 | 24 h | Recebe o filho por uns dias |
| **Dias com os avós** | +20 | 24 h | Só em saves antigos: volta da casa dos avós |
| **Coração generoso** | +20 | 8 h | Faz uma doação |
| **Esperança de família** | +20 | 24 h | Os pais voltam a namorar |
| **Salário no bolso** | +15 | 4 h | Recebe o salário |
| **Mesada na mão** | +15 | 6 h | Recebe a mesada |
| **Dever cumprido** | +15 | 6 h | Faz todas as tarefas do dia |
| **Abri mão da mesada** | +15 | 6 h | O filho abre mão da mesada |
| **Orgulho do filho** | +15 | 6 h | O filho abriu mão da mesada |
| **Pensão recebida** | +15 | 8 h | Recebe a pensão do filho |
| **Recurso aceito** | +15 | 8 h | O recurso da pensão é aceito |
| **Na casa do pai ou da mãe** | +15 | 24 h | Chega à outra casa |
| **De volta para casa** | +15 | 8 h | Volta para casa |
| **Dinheiro de volta** | +15 | 8 h | Recebe de volta tudo o que emprestou |
| **Ajuda na hora certa** | +15 | 8 h | Consegue dinheiro emprestado |
| **Conta a dois** | +15 | 12 h | Abre uma conta conjunta |
| **Vencedor** | +10 | 4 h | Ganha no pedra, papel e tesoura |
| **Pensão em dia** | +10 | 8 h | Paga a pensão |
| **Crédito aprovado** | +10 | 6 h | Consegue um empréstimo |
| **Ajuda do governo** | +10 | 6 h | Recebe um benefício |
| **Cofrinho rendendo** | +10 | 6 h | O cofrinho rende |

### Ruins

| Moodlet | Humor | Dura | Quando aparece |
|---|---|---|---|
| **Preso pela pensão** | -30 | 24 h | É preso por não pagar |
| **Guarda perdida** | -30 | 24 h | Perde a guarda |
| **Repoman na porta** | -20 | 4 h | O Repoman foi chamado |
| **Preocupado com as contas** | -15 | 8 h | Há 3 contas ou mais em aberto |
| **Levei um calote** | -15 | 8 h | Um Sim se nega a pagar o que deve |
| **Pensão vencendo** | -15 | 20 h | Último dia para pagar a pensão |
| **Pensão negada** | -15 | 8 h | O outro se nega a pagar pensão |
| **Parcela atrasada** | -15 | 8 h | Atrasa uma parcela |
| **Meus pais não voltam** | -15 | 12 h | Os pais não voltam |
| **Endividado** | -10 | 8 h | Há conta vencida |
| **Decepcionado** | -10 | 6 h | O filho não fez as tarefas |
| **Sem mesada** | -10 | 6 h | A mesada foi cortada ou veio zerada |
| **Obrigado pela justiça** | -10 | 8 h | A justiça o obriga a pagar |
| **Recurso negado** | -10 | 6 h | O recurso da pensão é negado |
| **Saudade do filho** | -10 | 24 h | O filho foi passar uns dias fora |
| **Pedido recusado** | -10 | 4 h | Ouve um não ao pedir emprestado |
| **Perdeu a disputa** | -5 | 2 h | Perde no pedra, papel e tesoura |

---

## Configurações: todas as opções
Abra em **BankruptSim › Configurações...**: a lista da esquerda tem as categorias, e a tabela tem as opções.
- **− e +** mudam números. O valor muda pelo tamanho do número atual e para em números redondos (de 7, o − vai a 6 e o
  + a 8).
- **Sim / Não** liga ou desliga.
- Tudo vale na hora e fica salvo no save.
- A aba **Ferramentas** mostra a versão do mod e do Mono Patcher e tem dois botões:
  - **Restaurar padrões...** — volta todas as opções ao padrão; não mexe em saldos, contas nem empréstimos.
  - **Devolver saldos à família...** — zera os saldos individuais e devolve o dinheiro ao fundo da família.

Os valores em "décimos de %" andam de 0,1 em 0,1: por exemplo, 0,5% e 1,5%.

### Geral (9)

Liga e desliga o mod e controla o que vale para tudo.

| Opção | Padrão | Faixa |
|---|---|---|
| Mod ativo | Sim | Sim / Não |
| Incluir famílias não jogadas | Sim | Sim / Não |
| Dinheiro da tela mostra saldo do Sim | Sim | Sim / Não |
| Compras no modo vivo: pagar primeiro com o saldo do Sim ativo | Sim | Sim / Não |
| Extrato: guardar movimentações (dias) | 7 | 1 a 60 |
| Toque de recolher do jogo | Não | Sim / Não (desligado: criança e adolescente não têm hora para voltar; ligue para voltar ao normal do jogo) |
| Preço da pizza | §75 | 0 a §100.000 — 0 = preço do jogo (§30) |
| Preço da faxineira, por visita | §180 | 0 a §100.000 — 0 = preço do jogo (§125) |
| Preço do mordomo, por semana | §4.500 | 0 a §100.000 — 0 = preço do jogo (§1.200) |

### Automático (6)

Cada pagamento do mod pode ser **automático** (o mod paga sozinho quando vence, se houver dinheiro) ou **manual** (vence,
chega o aviso, e o Sim que deve paga na **caixa de correio › Contas e impostos**). Vale para a família que você joga; as
outras famílias pagam sempre sozinhas.

| Opção | Padrão | Faixa |
|---|---|---|
| Pagar contas e impostos | Não | Sim / Não — Sim: paga do fundo da família quando as contas chegam |
| Pagar pensão dos filhos | Não | Sim / Não — Sim: quando a semana vence, o Sim paga sozinho; Não: 3 dias para pagar, senão é preso |
| Pagar parcelas de empréstimo | Sim | Sim / Não — Não: no dia avisa; a partir do dia seguinte, multa por dia sem pagar |
| Pagar mesada | Sim | Sim / Não — Não: o pai/mãe paga na caixa de correio (**Pagar mesada**) |
| Pagar dívidas entre Sims | Sim | Sim / Não — Não: o devedor paga na caixa de correio (**Pagar dívidas**) |
| Pagar pensão alimentícia | Sim | Sim / Não — Não: quem paga usa a caixa de correio (**Pagar pensão alimentícia**) |

### Contas (13)

As opções **"Contas fora do correio"** só agem em contas que não estão no papel do correio (carteiro desligado ou casa sem
caixa de correio). Com o carteiro ligado, quem chama o Repoman é o próprio jogo, no 3º dia.

| Opção | Padrão | Faixa |
|---|---|---|
| Cobrar contas | Sim | Sim / Não |
| Contas chegam pelo carteiro (pagar no correio, Repoman no 3º dia) | Sim | Sim / Não |
| Dia em que as contas chegam | Segunda-feira | Domingo a Sábado, ou "Por intervalo" |
| Intervalo entre contas (dias, se for por intervalo) | 7 | 1 a 365 |
| Prazo para pagar (dias) | 3 | 0 a 60 |
| Multa por atraso | 10% | 0 a 100% |
| Juros por dia de atraso | 1,0% | 0 a 100%, de 0,1 em 0,1 |
| Pagamento de contas: usar primeiro o saldo de quem paga | Não | Sim / Não |
| Substituir a conta semanal do jogo | Sim | Sim / Não |
| Água e energia vão para o cofre | Não | Sim / Não |
| Contas fora do correio: chamar o Repoman | Sim | Sim / Não |
| Contas fora do correio: Repoman após (dias de atraso) | 10 | 1 a 365 |
| Contas fora do correio: débito automático após (dias, 0=nunca) | 7 | 0 a 365 |

### Valor das contas (25)

Quanto custa cada conta, e quais existem.

| Opção | Padrão | Faixa |
|---|---|---|
| Valor mínimo de conta | §10 | §0 ou mais |
| Água | Sim | Sim / Não |
| Água: taxa base | §40 | §0 ou mais |
| Água: por morador | §15 | §0 ou mais |
| Energia | Sim | Sim / Não |
| Energia: taxa base | §60 | §0 ou mais |
| Energia: por morador | §20 | §0 ou mais |
| IPTU | Sim | Sim / Não |
| IPTU: alíquota sobre o imóvel | 0,5% | 0 a 100%, de 0,1 em 0,1 |
| IPVA | Sim | Sim / Não |
| IPVA: por veículo | §250 | §0 ou mais |
| Telefone celular (por morador) | Sim | Sim / Não |
| Telefone celular: por morador | §25 | §0 ou mais |
| Internet (se houver computador) | Sim | Sim / Não |
| Internet: valor | §150 | §0 ou mais |
| Telefone fixo (se houver telefone na casa) | Sim | Sim / Não |
| Telefone fixo: valor | §150 | §0 ou mais |
| Gás encanado (se houver fogão ou churrasqueira) | Sim | Sim / Não |
| Gás encanado: valor | §90 | §0 ou mais |
| Assinatura de TV (se houver televisão) | Sim | Sim / Não |
| Assinatura de TV: valor | §200 | §0 ou mais |
| Contas sobem com o dinheiro da família | Sim | Sim / Não |
| Aumento: a cada (fundos) | §10.000 | §1 ou mais |
| Aumento: % por faixa | 5% | 0 a 100% |
| Aumento: teto | 100% | 0 a 1.000% |

### Salário (6)

Como o dinheiro que entra é dividido.

| Opção | Padrão | Faixa |
|---|---|---|
| Dividir salário | Sim | Sim / Não |
| Parte do Sim | 50% | 0 a 100% |
| Valor fixo ao Sim (0 = usar %) | §0 | §0 ou mais |
| Outras rendas: parte do Sim | 50% | 0 a 100% |
| Outras famílias trabalham: salário e promoção (NPCs) | Sim | Sim / Não |
| Aposentadoria do jogo: parte do Sim | 100% | 0 a 100% |

### Impostos (8)

Quanto vai para o cofre do governo.

| Opção | Padrão | Faixa |
|---|---|---|
| Imposto de renda | 10% | 0 a 100% |
| Imposto sobre lucro de sociedade/propriedade | 15% | 0 a 100% |
| Imposto sobre patrimônio | Sim | Sim / Não |
| Patrimônio: a cada (dias) | 7 | 1 a 365 |
| Patrimônio: isento até | §20.000 | §0 ou mais |
| Patrimônio: faixa 2 a partir de | §100.000 | §0 ou mais |
| Patrimônio: alíquota faixa 1 | 0,5% | 0 a 100%, de 0,1 em 0,1 |
| Patrimônio: alíquota faixa 2 | 1,5% | 0 a 100%, de 0,1 em 0,1 |

### Benefícios (10)

O que o governo paga e para quem.

| Opção | Padrão | Faixa |
|---|---|---|
| Pagar benefícios | Sim | Sim / Não |
| Pagar a cada (dias) | 7 | 1 a 365 |
| Pagar só com dinheiro do cofre | Sim | Sim / Não |
| Imposto sobre benefícios | 0% | 0 a 100% |
| Aposentadoria (idosos) | §300 | §0 ou mais |
| Aposentadoria: pular quem já tem pensão do jogo | Sim | Sim / Não |
| Pensão pai/mãe solo (por filho) | §150 | §0 ou mais — o filho que já recebe pensão dos filhos não conta |
| Auxílio-desemprego | §200 | §0 ou mais |
| Auxílio baixa renda | §250 | §0 ou mais |
| Baixa renda: fundo total abaixo de | §3.000 | §0 ou mais |

### Banco (13)

Regras dos três tipos de empréstimo.

| Opção | Padrão | Faixa |
|---|---|---|
| Permitir empréstimos | Sim | Sim / Não |
| Parcela a cada (dias) | 7 | 1 a 365 |
| Multa por parcela atrasada | 5% | 0 a 100% |
| Máximo de empréstimos por Sim | 3 | 1 a 20 |
| Pessoal: limite | §20.000 | §0 ou mais |
| Pessoal: juros por parcela | 3,0% | 0 a 100%, de 0,1 em 0,1 |
| Pessoal: parcelas | 10 | 1 a 120 |
| Veículo: limite | §50.000 | §0 ou mais |
| Veículo: juros por parcela | 2,0% | 0 a 100%, de 0,1 em 0,1 |
| Veículo: parcelas | 20 | 1 a 120 |
| Imóvel: limite | §200.000 | §0 ou mais |
| Imóvel: juros por parcela | 1,0% | 0 a 100%, de 0,1 em 0,1 |
| Imóvel: parcelas | 40 | 1 a 240 |

### Mesada (11)

Pagamento, cofrinho e disputa pela mesada.

| Opção | Padrão | Faixa |
|---|---|---|
| Mesada e tarefas ativas | Sim | Sim / Não |
| Pagar a cada (dias) | 7 | 1 a 365 |
| Valor sugerido | §100 | §0 ou mais |
| Valor máximo | §500 | §1 ou mais |
| Parte que vai ao cofrinho | 100% | 0 a 100% |
| Rendimento semanal do cofrinho | 2,0% | 0 a 100%, de 0,1 em 0,1 |
| Espera para pedir de novo (dias) | 7 | 0 a 365 |
| Pedra, papel e tesoura: rodadas por partida | 5 | 1 a 15 |
| Chance do filho ganhar a disputa | 30% | 0 a 100% |
| Filho abre mão da mesada: relação sobe | 15 | 0 a 100 |
| Pais cortam a mesada: relação desce | 10 | 0 a 100 |

### Tarefas (10)

Quais tarefas contam e quanto valem.

| Opção | Padrão | Faixa |
|---|---|---|
| Tarefa: lição de casa | Sim | Sim / Não |
| Tarefa: lavar louça | Sim | Sim / Não |
| Tarefa: regar plantas | Sim | Sim / Não |
| Tarefa: arrumar a cama | Sim | Sim / Não |
| Tarefa: levar o lixo | Não | Sim / Não |
| Crianças e adolescentes fazem sozinhos as tarefas que faltam | Sim | Sim / Não |
| Tarefas sozinhos: hora do dia (0 = 17h) | 17h (0) | 0 a 23 (0 = 17h) |
| Pagamento por tarefa | §50 | §0 ou mais |
| Desconto por dia sem tarefas | 25% | 0 a 100% |
| Dias seguidos para cortar a mesada (0=nunca) | 3 | 0 a 60 |

### Família (8)

Educação, dívidas entre Sims e doações.

| Opção | Padrão | Faixa |
|---|---|---|
| Menu Educação (repreender, limpar, lição, cuidador) | Sim | Sim / Não |
| Dívidas entre Sims | Sim | Sim / Não |
| Dívidas: máximo de parcelas diárias | 3 | 1 a 3 |
| Dívidas: chance de recusa ou calote de Sim não controlado | 8% | 0 a 100% |
| Doações ocasionais | Sim | Sim / Não |
| Doações: chance de receber | 30% | 0 a 100% |
| Doações: sorteio a cada (dias) | 28 | 1 a 365 |
| Doações: valor por Sim da família | §500 | §0 ou mais |

### Separação e pensão (8)

Regras para pais e casais separados.

| Opção | Padrão | Faixa |
|---|---|---|
| Acerto na separação | Sim | Sim / Não |
| Acerto: % do saldo de quem paga | 20% | 0 a 100% |
| Pensão alimentícia semanal | §150 | §0 ou mais |
| Pensão: semanas | 8 | 0 a 520 |
| Pensão dos filhos | Sim | Sim / Não |
| Pensão: acréscimo por filho a mais | §50 | §0 ou mais — o pai paga o valor cheio (§100 a §1.000) só pelo 1º filho de cada família; cada filho a mais soma só isto |
| Pensão: teto por pai (0 = sem teto) | §1.500 | §0 ou mais — soma máxima por semana que um pai paga a uma família |
| Pai/mãe que paga visita os filhos (chance por dia) | 20% | 0 a 100% — às 16h, o pai/mãe de outra família vem visitar o filho |

### Transporte (12)

O que é cobrado e quanto cada idade paga.

| Opção | Padrão | Faixa |
|---|---|---|
| Cobrar transporte | Sim | Sim / Não |
| Cobrar táxi | Sim | Sim / Não |
| Preço do táxi (adulto) | §20 | §0 a §10.000 |
| Cobrar metrô | Sim | Sim / Não |
| Preço do metrô (adulto) | §15 | §0 a §10.000 |
| Cobrar hovertáxi (futuro) | Sim | Sim / Não |
| Preço do hovertáxi (adulto) | §20 | §0 a §10.000 |
| Cobrar trem do futuro | Sim | Sim / Não |
| Preço do trem do futuro (adulto) | §15 | §0 a §10.000 |
| Criança paga (do preço) | 50% | 0 a 100% |
| Adolescente paga (do preço) | 70% | 0 a 100% |
| Idoso paga (do preço) | 50% | 0 a 100% |

### Avisos (13)

O que aparece na tela. Desligar um aviso não desliga a cobrança.

| Opção | Padrão | Faixa |
|---|---|---|
| Moodlets do mod (humores) | Sim | Sim / Não |
| Contas: chegaram, foram pagas, Repoman | Sim | Sim / Não |
| Contas: lembrete (vencendo ou atrasadas) | Sim | Sim / Não |
| Contas: lembrete com quantos dias de antecedência | 1 | 0 a 14 |
| Tarefa feita / pai decepcionado | Sim | Sim / Não |
| Mesada (paga, cortada, sem dinheiro) | Sim | Sim / Não |
| Doações recebidas | Sim | Sim / Não |
| Separação e pensão alimentícia | Sim | Sim / Não |
| Benefícios recebidos | Sim | Sim / Não |
| Parcelas de empréstimo atrasadas | Sim | Sim / Não |
| Imposto sobre patrimônio | Sim | Sim / Não |
| Transporte pago | Sim | Sim / Não |
| Resumo semanal (só para o Fundador) | Não | Sim / Não |

---

## Usar com outros mods

O mod não substitui nada do jogo, então costuma conviver bem com outros. Os casos que pedem atenção são os de mods que **também mexem em
dinheiro**.

### Town Stories
Os dois conversam sozinhos. Quando o Town assume uma parte, o BankruptSim para a dele:

| Parte | Como fica |
|---|---|
| **Contas da casa e empréstimos** | Ficam com o Town. Somem do nosso correio e do nosso banco |
| **Dinheiro na mão do Sim** | Deixa de existir. O que estava lá vai para o fundo da família, e a tela mostra o saldo do Plumbank |
| **O que o Sim recebe pelo BankruptSim** (dívida cobrada, pensão, benefícios) | Vai para o fundo da família |
| **Salário** | O Town divide e cobra o imposto |
| **Mesada e cofrinho** | Continuam nossos, separados da poupança do Town |
| **Pensões, visitas, guarda e educação** | Continuam nossos |
| **Chave da casa** | Vale só a do Town, se ela estiver ligada lá |

> Faça uma cópia do save antes de usar os dois juntos: o dinheiro que passa da mão para o fundo da família não volta sozinho.

### NRaas StoryProgression (módulo Money)
Com a opção **UnifiedBilling** ligada, ele também cobra contas das famílias que você não joga, e elas pagam **duas vezes**. Desligue uma
das duas:
- a **UnifiedBilling**, no NRaas; ou
- **Configurações › Geral › Incluir famílias não jogadas**, no BankruptSim.

### Cloud UI
O mod funciona com ou sem ela.

### Outros mods de contas
Se a casa receber conta em dobro, desligue as contas de um dos dois. No BankruptSim: **Configurações › Contas › Cobrar contas**.

---

## Problemas comuns

**O aviso do mod não aparece ao carregar o save.**
Confira se o Mono Patcher está instalado e se o `Economia.package` está em `Mods\Packages`. Depois, com o jogo fechado, apague o
`scriptCache.package`.

**Atualizei, mas o jogo mostra a versão antiga.**
Procure outro `Economia.package` dentro da pasta Mods, apague o antigo e apague também o `scriptCache.package`.

**O dinheiro da tela diminuiu ou está zerado.**
O canto da tela mostra só o saldo do Sim. O resto está no fundo da família. Para mostrar o total, desligue **Configurações › Geral ›
Dinheiro da tela mostra saldo do Sim**.

**Não recebi benefícios.**
O cofre do governo pode estar vazio. Veja em **Banco › Cofre do governo**. Se quiser receber mesmo assim, desligue **Benefícios › Pagar
só com dinheiro do cofre**.

**O cofrinho não rendeu.**
O rendimento também sai do cofre do governo.

**A opção "Abrir o cofrinho" não aparece na cama.**
A cama precisa ser **da criança** (opção de dono da cama, do próprio jogo). Apagada quer dizer cofrinho vazio.

**O pai ou a mãe não vem visitar.**
A chance é de 20% por dia, com folga de 3 dias entre visitas. Ele também precisa estar de folga, e o filho, em casa. Aumente a chance em
**Separação e pensão**.

**A visita não toca a campainha.**
O jogo ignora a porta quando o cômodo dela tem vaso, banheira ou chuveiro. O mod corrige isso na casa que você joga, mas ajuda
**definir a porta da frente**.

**Recebi contas em dobro.**
Outro mod também está cobrando. Veja [Usar com outros mods](#usar-com-outros-mods).

**Meu Sim foi preso.**
A pensão dos filhos venceu há mais de 3 dias. Ligue o pagamento automático para não acontecer de novo.

**Quero testar sem esperar os dias.**
Digite `testingcheatsenabled true` no console e abra a caixa de correio. O menu **DEBUG Economia** faz as contas chegarem, chama o
Repoman, vence a pensão e chama a polícia. Use numa cópia do save.

---

## Limitações

- O **Repoman** só vem na casa que você está jogando.
- **Não há despejo:** quem não paga perde objetos, mas não a casa.
- O **empréstimo de veículo ou imóvel** só entrega o dinheiro. O mod não prende o que você comprou ao contrato.
- **Não há auxílio-invalidez**, porque o jogo não tem essa condição.
- No **pedra, papel e tesoura**, o placar é do mod e a animação é do jogo. Os dois podem não coincidir.
- O **dinheiro do canto da tela** usa uma parte interna do jogo. Se ela mudar, volta a mostrar o total.
- O **cofre do governo** não é um objeto do mapa: ele existe só no Banco.

---

## O código

Escrito em **C# 7.3**, para o .NET 2.0 que o jogo usa. O projeto é `src/Economia/Economia.csproj`.

| Pasta | O que tem |
|---|---|
| `src/Economia/` | Entrada do mod e a porta para outros mods assumirem partes |
| `src/Economia/Core/` | As regras: banco, contas, impostos, benefícios, empréstimos, mesada, pensão, guarda, visitas, babá, relógio diário, configurações e o que vai para o save |
| `src/Economia/UI/` | Menus, interações, janelas e o dinheiro do canto da tela |

Alguns arquivos para se localizar:

| Arquivo | Cuida de |
|---|---|
| `EconomiaPlugin.cs` | Carregar o mod e mostrar a versão |
| `Core/Bank.cs` | De quem é cada dinheiro |
| `Core/Bills.cs` | Contas, multa, juros e Repoman |
| `Core/Taxes.cs` e `Core/Benefits.cs` | Impostos, cofre e benefícios |
| `Core/Family.cs` | Mesada, tarefas, doações e separação |
| `Core/ChildSupport.cs` e `Core/SupportVisit.cs` | Pensão dos filhos e visitas |
| `Core/Settings.cs` | As 152 opções |
| `Core/Data.cs` | O que é gravado no save |
| `UI/Menu.cs` | Onde cada opção aparece |

**Aqui não ficam** o pacote pronto, as imagens, os layouts das janelas, as traduções nem as DLLs do jogo. As DLLs são da Electronic Arts
e não podem ser distribuídas. Sem esses arquivos, o projeto **não compila nem vira um mod pronto** só com o que está aqui.

---

## Créditos e licença

Feito com o **Mono Patcher**, de LazyDuchess. A bronca foi baseada na ideia do mod *Scolding*, de icarusallsorts; o arquivo dele não está
incluído. The Sims 3 é marca da Electronic Arts, e este mod não é oficial.

**Todos os direitos reservados.** É proibido copiar, modificar, reenviar ou usar o código ou os arquivos deste mod sem autorização por
escrito. Veja o arquivo `LICENSE`.

Quer traduzir para outro idioma ou usar alguma parte? Entre em contato pelo GitHub (**nyousl**).

import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { brl, competenciaAtual, deslocarMes, documento, mensagemErro, mesAnoIso, mesCurto } from '../../core/formato';
import { OPCOES_REFERENCIA } from '../../core/rotulos';
import { camposParaTexto, ClienteResumo, Recorrencia, ReferenciaServico, ServicoResumo, temCampo } from '../../core/modelos';
import { SituacaoBadge } from '../../compartilhado/situacao';
import { TextoVariavel } from '../../compartilhado/texto-variavel';
import { ClienteDialog } from '../cadastros/cliente-dialog';
import { ServicoDialog } from '../cadastros/servico-dialog';

/** Recorrência = cliente + serviço (escolhidos do cadastro) + o que muda por mês. */
@Component({
  selector: 'app-recorrencia-form',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatCheckboxModule, MatIconModule, SituacaoBadge, TextoVariavel],
  template: `
    <div class="pagina estreita">
      <a class="voltar" routerLink="/recorrencias"><mat-icon class="i-18">arrow_back</mat-icon> Recorrências</a>
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>
            {{ id() ? (rec()?.identificacao ?? 'Recorrência') : 'Nova recorrência' }}
            @if (rec(); as r) {
              <span class="situacao" [class.s-Emitida]="r.ativa" [class.s-Ignorada]="!r.ativa">{{ r.ativa ? 'Ativa' : 'Inativa' }}</span>
            }
          </h1>
          <p class="subtitulo">Gera uma linha por mês de emissão. O valor é preenchido a cada mês.</p>
        </div>
        @if (rec(); as r) {
          <div class="acoes">
            <button mat-stroked-button (click)="alternarAtiva(r)">
              <mat-icon>{{ r.ativa ? 'pause_circle' : 'play_circle' }}</mat-icon> {{ r.ativa ? 'Desativar' : 'Reativar' }}
            </button>
          </div>
        }
      </header>

      <div class="pilha">
        <form class="cartao formulario" [formGroup]="form" (ngSubmit)="salvar()">
          <div class="secoes">
            <section class="secao-form">
              <div class="sobre">
                <h2><mat-icon>handshake</mat-icon> Cliente e serviço</h2>
                <p>Quem recebe a nota e o que foi prestado. Os dados vêm dos cadastros.</p>
              </div>
              <div class="corpo grade">
                <div class="campo">
                  <div class="rotulo-linha">
                    <label for="rec-cliente">Cliente</label>
                    <button type="button" class="acao-rotulo" (click)="novoCliente()"><mat-icon>add</mat-icon> Novo cliente</button>
                  </div>
                  <select id="rec-cliente" formControlName="clienteId">
                    <option [ngValue]="null" disabled>Selecione o cliente</option>
                    @for (c of clientes(); track c.id) {
                      <option [ngValue]="c.id">{{ c.nome }} — {{ doc(c.documento) }}{{ c.issRetido ? ' · retém ISS' : '' }}</option>
                    }
                  </select>
                </div>
                <div class="campo">
                  <div class="rotulo-linha">
                    <label for="rec-servico">Serviço</label>
                    <button type="button" class="acao-rotulo" (click)="novoServico()"><mat-icon>add</mat-icon> Novo serviço</button>
                  </div>
                  <select id="rec-servico" formControlName="servicoCatalogoId">
                    <option [ngValue]="null" disabled>Selecione o serviço</option>
                    @for (s of servicos(); track s.id) {
                      <option [ngValue]="s.id">{{ s.nome }}</option>
                    }
                  </select>
                </div>
              </div>
            </section>

            <section class="secao-form">
              <div class="sobre">
                <h2><mat-icon>notes</mat-icon> Texto da nota</h2>
                <p>Vazio usa o texto do serviço. Preencha só se esta recorrência precisar de um texto diferente.</p>
              </div>
              <div class="corpo grade">
                <app-texto-variavel
                  [controle]="form.get('descricaoPersonalizada')"
                  rotulo="Descrição própria"
                  [opcional]="true"
                  [linhas]="3"
                  [placeholder]="servicoEscolhido()?.descricao ?? 'Usa a descrição do serviço'"
                  [emissao]="emissaoExemplo"
                  [referencia]="referenciaExemplo()"
                />
                <app-texto-variavel
                  [controle]="form.get('informacoesComplementaresPersonalizadas')"
                  rotulo="Informações complementares próprias"
                  [opcional]="true"
                  [linhas]="2"
                  [mostrarDica]="false"
                  [emissao]="emissaoExemplo"
                  [referencia]="referenciaExemplo()"
                />
              </div>
            </section>

            <section class="secao-form">
              <div class="sobre">
                <h2><mat-icon>calendar_month</mat-icon> Mês a mês</h2>
                <p>Qual mês de serviço cada nota cobre e o que precisa ser revisado antes de emitir.</p>
              </div>
              <div class="corpo grade">
                <div class="campo c-6">
                  <label for="rec-referencia">Mês do serviço prestado</label>
                  <select id="rec-referencia" formControlName="referenciaServico">
                    @for (o of opcoesReferencia; track o.valor) {
                      <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                    }
                  </select>
                  <small>Pode ser ajustado em cada linha do mês.</small>
                </div>
                <fieldset class="revisar" [formGroup]="variaveis">
                  <legend>Revisar todo mês</legend>
                  <small>A linha só pode ser marcada como pronta depois que estes campos forem revisados.</small>
                  <div class="checks">
                    <mat-checkbox [checked]="true" [disabled]="true">Valor</mat-checkbox>
                    <mat-checkbox formControlName="Descricao">Descrição</mat-checkbox>
                    <mat-checkbox formControlName="InformacoesComplementares">Informações complementares</mat-checkbox>
                  </div>
                </fieldset>
              </div>
            </section>

            <section class="secao-form">
              <div class="sobre">
                <h2><mat-icon>lock</mat-icon> Uso interno</h2>
                <p>Não aparece na nota.</p>
              </div>
              <div class="corpo grade">
                <div class="campo">
                  <label for="rec-identificacao">Identificação <span class="opcional">opcional</span></label>
                  <input id="rec-identificacao" formControlName="identificacao" [placeholder]="identificacaoSugerida()" />
                  <small>Nome da linha na lista do mês. Vazio usa “{{ identificacaoSugerida() }}”.</small>
                </div>
                <div class="campo">
                  <label for="rec-obs">Observações <span class="opcional">opcional</span></label>
                  <textarea id="rec-obs" formControlName="observacoes" rows="2"></textarea>
                </div>
              </div>
            </section>
          </div>

          @if (erros().length) {
            <div class="erros-form" role="alert">
              <mat-icon class="i-18">error</mat-icon>
              <ul>
                @for (e of erros(); track e) {
                  <li>{{ e }}</li>
                }
              </ul>
            </div>
          }
          <div class="rodape-form">
            <span class="nota">Alterações não mudam meses já abertos nem notas emitidas.</span>
            <a mat-stroked-button routerLink="/recorrencias">Cancelar</a>
            <button mat-flat-button type="submit" [disabled]="salvando()">Salvar</button>
          </div>
        </form>

        @if (rec(); as r) {
          <section class="cartao">
            <div class="cabecalho-cartao">
              <div class="titulos">
                <h2>Dados dos próximos meses</h2>
                <p>Copiados para cada linha quando o mês é aberto.</p>
              </div>
            </div>
            <div class="corpo-cartao">
              <dl class="definicoes">
                <dt>Tomador</dt>
                <dd>{{ r.tomador.nome }} · <span class="nums">{{ doc(r.tomador.documento) }}</span></dd>
                <dt>Descrição</dt>
                <dd class="pre">{{ r.servico.descricao }}</dd>
                <dt>Códigos</dt>
                <dd>
                  Nacional {{ r.servico.codigoTributacaoNacional || '—' }} · NBS {{ r.servico.codigoNbs || '—' }} · ISS
                  {{ r.servico.issRetido ? 'retido' : 'não retido' }}
                </dd>
              </dl>
            </div>
          </section>

          <section class="cartao">
            <div class="cabecalho-cartao">
              <div class="titulos">
                <h2>Histórico</h2>
                <p>Uma linha por mês de emissão.</p>
              </div>
            </div>
            @if (r.historico.length) {
              <div class="tabela-wrap">
                <table class="tabela">
                  <thead>
                    <tr>
                      <th>Emissão</th>
                      <th>Serviço</th>
                      <th class="num">Valor</th>
                      <th>Situação</th>
                      <th>NFS-e</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (h of r.historico; track h.notaId) {
                      <tr class="clicavel">
                        <td><a class="link-linha nums" [routerLink]="['/competencias', h.ano, h.mes]">{{ mesCurto(h.ano, h.mes) }}</a></td>
                        <td class="secundario">{{ mesAno(h.mesReferencia) }}</td>
                        <td class="num">{{ brl(h.valor) }}</td>
                        <td><app-situacao [situacao]="h.situacao" /></td>
                        <td class="secundario nums">{{ h.numeroNfse ?? '—' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <p class="corpo-cartao suave" style="margin: 0">Ainda não há linhas geradas para esta recorrência.</p>
            }
          </section>
        }
      </div>
    </div>
  `,
  styles: `
    h1 {
      display: flex;
      align-items: center;
      gap: 10px;
      flex-wrap: wrap;
    }
    .formulario {
      padding: 8px 24px 20px;
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .revisar {
      border: 0;
      padding: 0;
      margin: 0;
      min-width: 0;
      legend {
        padding: 0;
        font-size: 13px;
        font-weight: 500;
      }
      small {
        display: block;
        font-size: 12px;
        color: var(--texto-2);
        margin-top: 2px;
      }
      .checks {
        display: flex;
        flex-wrap: wrap;
        gap: 4px 20px;
        margin: 6px 0 0 -10px;
      }
    }
  `,
})
export class RecorrenciaFormPagina implements OnInit {
  readonly id = input<string>();
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);
  private readonly snack = inject(MatSnackBar);
  private readonly dialog = inject(MatDialog);
  protected readonly rec = signal<Recorrencia | null>(null);
  protected readonly clientes = signal<ClienteResumo[]>([]);
  protected readonly servicos = signal<ServicoResumo[]>([]);
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);
  protected readonly brl = brl;
  protected readonly doc = documento;
  protected readonly mesCurto = mesCurto;
  protected readonly mesAno = mesAnoIso;
  protected readonly opcoesReferencia = OPCOES_REFERENCIA;
  protected readonly emissaoExemplo = competenciaAtual();

  protected readonly variaveis = this.fb.nonNullable.group({ Descricao: false, InformacoesComplementares: false });
  protected readonly form = this.fb.group({
    clienteId: [null as number | null],
    servicoCatalogoId: [null as number | null],
    descricaoPersonalizada: [''],
    informacoesComplementaresPersonalizadas: [''],
    identificacao: [''],
    referenciaServico: ['MesAnterior' as ReferenciaServico],
    observacoes: [''],
  });
  private readonly valores = signal(this.form.getRawValue());
  protected readonly servicoEscolhido = computed(() => this.servicos().find((s) => s.id === this.valores().servicoCatalogoId));
  protected readonly referenciaExemplo = computed(() => {
    const e = this.emissaoExemplo;
    return this.valores().referenciaServico === 'MesmoMes' ? e : deslocarMes(e.ano, e.mes, -1);
  });
  protected readonly identificacaoSugerida = computed(() => {
    const c = this.clientes().find((x) => x.id === this.valores().clienteId);
    const s = this.servicoEscolhido();
    return c && s ? `${c.nome} — ${s.nome}` : 'Cliente — Serviço';
  });

  constructor() {
    this.form.valueChanges.subscribe(() => this.valores.set(this.form.getRawValue()));
  }

  ngOnInit(): void {
    this.carregarListas();
    const id = Number(this.id());
    if (id) {
      this.api.recorrencia(id).subscribe((r) => this.preencher(r));
    } else {
      const cliente = Number(this.rota.snapshot.queryParamMap.get('cliente'));
      if (cliente) this.form.patchValue({ clienteId: cliente });
    }
  }

  private carregarListas(): void {
    this.api.clientes(false).subscribe((l) => this.clientes.set(l));
    this.api.servicos(false).subscribe((l) => this.servicos.set(l));
  }

  private preencher(r: Recorrencia): void {
    this.rec.set(r);
    this.form.patchValue({
      clienteId: r.clienteId,
      servicoCatalogoId: r.servicoCatalogoId,
      descricaoPersonalizada: r.descricaoPersonalizada ?? '',
      informacoesComplementaresPersonalizadas: r.informacoesComplementaresPersonalizadas ?? '',
      identificacao: r.identificacao,
      referenciaServico: r.referenciaServico,
      observacoes: r.observacoes ?? '',
    });
    this.variaveis.setValue({
      Descricao: temCampo(r.camposVariaveis, 'Descricao'),
      InformacoesComplementares: temCampo(r.camposVariaveis, 'InformacoesComplementares'),
    });
    // Cliente/serviço inativos continuam visíveis na recorrência que já os usa.
    if (r.clienteId && !this.clientes().some((c) => c.id === r.clienteId))
      this.api.clientes(true).subscribe((l) => this.clientes.set(l.filter((c) => c.ativo || c.id === r.clienteId)));
    if (r.servicoCatalogoId && !this.servicos().some((s) => s.id === r.servicoCatalogoId))
      this.api.servicos(true).subscribe((l) => this.servicos.set(l.filter((s) => s.ativo || s.id === r.servicoCatalogoId)));
  }

  protected novoCliente(): void {
    this.dialog
      .open(ClienteDialog, { data: { id: null }, width: '760px', autoFocus: false })
      .afterClosed()
      .subscribe((c) => {
        if (!c) return;
        this.api.clientes(false).subscribe((l) => {
          this.clientes.set(l);
          this.form.patchValue({ clienteId: c.id });
        });
      });
  }

  protected novoServico(): void {
    this.dialog
      .open(ServicoDialog, { data: { id: null }, width: '820px', autoFocus: false })
      .afterClosed()
      .subscribe((s) => {
        if (!s) return;
        this.api.servicos(false).subscribe((l) => {
          this.servicos.set(l);
          this.form.patchValue({ servicoCatalogoId: s.id });
        });
      });
  }

  protected salvar(): void {
    const v = this.form.getRawValue();
    if (!v.clienteId || !v.servicoCatalogoId) {
      this.erros.set(['Selecione o cliente e o serviço.']);
      return;
    }
    const vars = Object.entries(this.variaveis.getRawValue())
      .filter(([, marcado]) => marcado)
      .map(([k]) => k);
    const dto = {
      identificacao: v.identificacao || null,
      clienteId: v.clienteId,
      servicoCatalogoId: v.servicoCatalogoId,
      descricaoPersonalizada: v.descricaoPersonalizada || null,
      informacoesComplementaresPersonalizadas: v.informacoesComplementaresPersonalizadas || null,
      camposVariaveis: camposParaTexto(vars),
      referenciaServico: (v.referenciaServico ?? 'MesAnterior') as ReferenciaServico,
      observacoes: v.observacoes || null,
      versao: this.rec()?.versao ?? null,
    };
    this.salvando.set(true);
    this.erros.set([]);
    const r = this.rec();
    (r ? this.api.atualizarRecorrencia(r.id, dto) : this.api.criarRecorrencia(dto)).subscribe({
      next: (salva) => {
        this.salvando.set(false);
        this.snack.open('Recorrência salva.');
        if (!r) void this.router.navigate(['/recorrencias', salva.id]);
        else this.preencher(salva);
      },
      error: (e) => {
        const m = mensagemErro(e);
        this.erros.set([m.titulo, ...m.erros]);
        this.salvando.set(false);
      },
    });
  }

  protected alternarAtiva(r: Recorrencia): void {
    const msg = r.ativa
      ? 'Desativar esta recorrência? Ela deixa de gerar linhas nos próximos meses. O histórico e as linhas já geradas são preservados.'
      : 'Reativar esta recorrência? Ela voltará a gerar linhas nas próximas aberturas de mês.';
    if (!confirm(msg)) return;
    this.api.definirAtiva(r.id, !r.ativa).subscribe({
      next: () => this.api.recorrencia(r.id).subscribe((x) => this.preencher(x)),
      error: (e) => this.erros.set([mensagemErro(e).titulo]),
    });
  }
}

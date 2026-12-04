import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { brl, documento, mensagemErro, mesAnoIso, mesCurto } from '../../core/formato';
import { OPCOES_REFERENCIA } from '../../core/rotulos';
import { camposParaTexto, ClienteResumo, Recorrencia, ReferenciaServico, ServicoResumo, temCampo } from '../../core/modelos';
import { SituacaoBadge } from '../../compartilhado/situacao';
import { ClienteDialog } from '../cadastros/cliente-dialog';
import { ServicoDialog } from '../cadastros/servico-dialog';

/** Recorrência = cliente + serviço (escolhidos do cadastro) + o que muda por mês. */
@Component({
  selector: 'app-recorrencia-form',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    SituacaoBadge,
  ],
  template: `
    <div class="conteudo">
      <div class="titulo-pagina">
        <a mat-icon-button routerLink="/recorrencias" aria-label="Voltar"><mat-icon>arrow_back</mat-icon></a>
        <h1>{{ id() ? 'Recorrência' : 'Nova recorrência' }}</h1>
        @if (rec(); as r) {
          <span class="situacao" [class.s-Emitida]="r.ativa" [class.s-Ignorada]="!r.ativa">{{ r.ativa ? 'Ativa' : 'Inativa' }}</span>
        }
        <span class="espaco"></span>
        @if (rec(); as r) {
          <button mat-stroked-button (click)="alternarAtiva(r)">
            <mat-icon>{{ r.ativa ? 'pause_circle' : 'play_circle' }}</mat-icon> {{ r.ativa ? 'Desativar' : 'Reativar' }}
          </button>
        }
      </div>

      <form [formGroup]="form" (ngSubmit)="salvar()">
        <fieldset class="secao">
          <legend>Cliente e serviço</legend>
          <div class="escolha">
            <mat-form-field>
              <mat-label>Cliente</mat-label>
              <mat-select formControlName="clienteId">
                @for (c of clientes(); track c.id) {
                  <mat-option [value]="c.id">{{ c.nome }} — {{ doc(c.documento) }}{{ c.issRetido ? ' (retém ISS)' : '' }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
            <button mat-stroked-button type="button" (click)="novoCliente()"><mat-icon>person_add</mat-icon> Novo cliente</button>
          </div>
          <div class="escolha">
            <mat-form-field>
              <mat-label>Serviço</mat-label>
              <mat-select formControlName="servicoCatalogoId">
                @for (s of servicos(); track s.id) {
                  <mat-option [value]="s.id">{{ s.nome }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
            <button mat-stroked-button type="button" (click)="novoServico()"><mat-icon>add</mat-icon> Novo serviço</button>
          </div>
          @if (servicoEscolhido(); as s) {
            <p class="pequeno suave">Descrição padrão do serviço: <em>{{ s.descricao }}</em></p>
          }
          <div class="grade-form">
            <mat-form-field class="largo">
              <mat-label>Descrição própria desta recorrência (opcional)</mat-label>
              <textarea matInput formControlName="descricaoPersonalizada" rows="2"
                placeholder="Deixe vazio para usar a descrição padrão do serviço"></textarea>
              <mat-hint>Aceita marcadores, ex.: MÊS DE REFERÊNCIA {{ '{MES_REFERENCIA}' }}</mat-hint>
            </mat-form-field>
            <mat-form-field class="largo">
              <mat-label>Informações complementares próprias (opcional)</mat-label>
              <textarea matInput formControlName="informacoesComplementaresPersonalizadas" rows="2"></textarea>
            </mat-form-field>
            <mat-form-field class="largo">
              <mat-label>Identificação interna (opcional)</mat-label>
              <input matInput formControlName="identificacao" [placeholder]="identificacaoSugerida()" />
              <mat-hint>Vazio: "{{ identificacaoSugerida() }}"</mat-hint>
            </mat-form-field>
          </div>
        </fieldset>
        <fieldset class="secao">
          <legend>Mês do serviço e campos variáveis</legend>
          <div class="grade-form">
            <mat-form-field>
              <mat-label>Mês de referência do serviço</mat-label>
              <mat-select formControlName="referenciaServico">
                @for (o of opcoesReferencia; track o.valor) {
                  <mat-option [value]="o.valor">{{ o.rotulo }}</mat-option>
                }
              </mat-select>
              <mat-hint>Padrão das linhas; cada linha pode ser ajustada no mês de emissão</mat-hint>
            </mat-form-field>
          </div>
          <p class="pequeno suave">
            O <strong>valor</strong> é sempre preenchido a cada mês. Marque também os campos que devem ser revisados e podem
            mudar mês a mês: a linha só poderá ser marcada como pronta depois da revisão.
          </p>
          <div class="checks" [formGroup]="variaveis">
            <mat-checkbox [checked]="true" [disabled]="true">Valor (sempre)</mat-checkbox>
            <mat-checkbox formControlName="Descricao">Descrição do serviço</mat-checkbox>
            <mat-checkbox formControlName="InformacoesComplementares">Informações complementares</mat-checkbox>
          </div>
        </fieldset>
        <fieldset class="secao">
          <legend>Observações internas</legend>
          <mat-form-field style="width: 100%">
            <textarea matInput formControlName="observacoes" rows="2"></textarea>
          </mat-form-field>
        </fieldset>
        @if (erros().length) {
          <div class="cartao erro-texto" role="alert">
            @for (e of erros(); track e) {
              <div>{{ e }}</div>
            }
          </div>
        }
        <div class="botoes">
          <p class="pequeno suave">Alterações aqui não modificam meses já abertos nem notas emitidas.</p>
          <span class="espaco"></span>
          <a mat-button routerLink="/recorrencias">Cancelar</a>
          <button mat-flat-button type="submit" [disabled]="salvando()">Salvar</button>
        </div>
      </form>

      @if (rec(); as r) {
        <fieldset class="secao">
          <legend>Dados que serão usados nos próximos meses</legend>
          <dl class="dados">
            <dt>Tomador</dt>
            <dd>{{ r.tomador.nome }} — {{ doc(r.tomador.documento) }}</dd>
            <dt>Descrição</dt>
            <dd>{{ r.servico.descricao }}</dd>
            <dt>Códigos</dt>
            <dd>cTribNac {{ r.servico.codigoTributacaoNacional || '—' }} · NBS {{ r.servico.codigoNbs || '—' }} · ISS {{ r.servico.issRetido ? 'retido' : 'não retido' }}</dd>
          </dl>
        </fieldset>
        <fieldset class="secao">
          <legend>Histórico desta recorrência (por mês de emissão)</legend>
          @for (h of r.historico; track h.notaId) {
            <a class="hist" [routerLink]="['/competencias', h.ano, h.mes]">
              <span>{{ mesCurto(h.ano, h.mes) }} <span class="suave pequeno">serviço {{ mesAno(h.mesReferencia) }}</span></span>
              <span>{{ brl(h.valor) }}</span>
              <app-situacao [situacao]="h.situacao" />
              <span class="suave pequeno">{{ h.numeroNfse ?? '' }}</span>
            </a>
          } @empty {
            <p class="suave">Ainda não há linhas geradas para esta recorrência.</p>
          }
        </fieldset>
      }
    </div>
  `,
  styles: `
    .escolha {
      display: flex;
      gap: 8px;
      align-items: flex-start;
      flex-wrap: wrap;
      mat-form-field {
        flex: 1;
        min-width: 260px;
      }
      button {
        margin-top: 8px;
      }
    }
    .checks {
      display: flex;
      gap: 16px;
      flex-wrap: wrap;
    }
    .botoes {
      display: flex;
      align-items: center;
      gap: 8px;
      flex-wrap: wrap;
      margin-bottom: 24px;
      .espaco {
        flex: 1;
      }
    }
    .dados {
      display: grid;
      grid-template-columns: 120px 1fr;
      gap: 4px 12px;
      margin: 0;
      dt {
        color: var(--texto-suave);
      }
      dd {
        margin: 0;
      }
    }
    .hist {
      display: grid;
      grid-template-columns: 220px 120px 180px 1fr;
      align-items: center;
      gap: 8px;
      padding: 6px 4px;
      border-bottom: 1px solid #eceff3;
      color: inherit;
      text-decoration: none;
      &:hover {
        background: #f7f9fc;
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
      .open(ClienteDialog, { data: { id: null }, width: '760px', maxWidth: '100vw', autoFocus: false })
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
      .open(ServicoDialog, { data: { id: null }, width: '860px', maxWidth: '100vw', autoFocus: false })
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

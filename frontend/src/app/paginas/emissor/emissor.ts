import { Component, ElementRef, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Api } from '../../core/api';
import { dataHoraBr, mensagemErro } from '../../core/formato';
import { Emissor, Sistema } from '../../core/modelos';
import { OPCOES_APURACAO, OPCOES_DATA_COMPETENCIA, OPCOES_REGIME_ESPECIAL, OPCOES_SIMPLES, OPCOES_TOTAIS_TRIBUTOS } from '../../core/rotulos';
import { ErroCampo } from '../../compartilhado/campo';
import { CamposEndereco, conferirFormulario, formEndereco, limpar } from '../../compartilhado/formularios';
import { Mascara, validarCnpj } from '../../compartilhado/mascara';
import { ApagarDadosDialog } from './apagar-dados';

/** Endereço do emissor: o código IBGE é obrigatório (define o município emissor da DPS). */
function enderecoDoEmissor(fb: FormBuilder, e?: Emissor['endereco'] | null) {
  const g = formEndereco(fb, e);
  g.get('codigoMunicipio')!.addValidators(Validators.required);
  return g;
}

@Component({
  selector: 'app-emissor',
  imports: [ReactiveFormsModule, MatButtonModule, MatIconModule, CamposEndereco, Mascara, ErroCampo],
  template: `
    <div class="pagina estreita">
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>Emissor</h1>
          <p class="subtitulo">
            Prestador que emite as notas.
            @if (emissor()?.atualizadoEm) {
              Atualizado em {{ dataHora(emissor()!.atualizadoEm) }}.
            }
          </p>
        </div>
      </header>

      <form class="cartao formulario" [formGroup]="form" (ngSubmit)="salvar()">
        <div class="secoes">
          <section class="secao-form">
            <div class="sobre">
              <h2><mat-icon>badge</mat-icon> Dados cadastrais</h2>
              <p>Identificação do prestador na nota.</p>
            </div>
            <div class="corpo grade">
              <div class="campo c-8">
                <label for="em-razao">Razão social</label>
                <input id="em-razao" formControlName="razaoSocial" />
                <app-erro-campo [controle]="form.get('razaoSocial')" mensagem="Informe a razão social." />
              </div>
              <div class="campo c-4">
                <label for="em-cnpj">CNPJ</label>
                <input id="em-cnpj" formControlName="cnpj" mascara="documento" class="nums" />
                <app-erro-campo [controle]="form.get('cnpj')" mensagem="Informe um CNPJ válido." />
              </div>
              <div class="campo c-6">
                <label for="em-fantasia">Nome fantasia <span class="opcional">opcional</span></label>
                <input id="em-fantasia" formControlName="nomeFantasia" />
              </div>
              <div class="campo c-6">
                <label for="em-im">Inscrição municipal <span class="opcional">opcional</span></label>
                <input id="em-im" formControlName="inscricaoMunicipal" />
              </div>
              <div class="campo c-6">
                <label for="em-email">E-mail <span class="opcional">opcional</span></label>
                <input id="em-email" formControlName="email" type="email" />
                <app-erro-campo [controle]="form.get('email')" mensagem="E-mail inválido." />
              </div>
              <div class="campo c-6">
                <label for="em-telefone">Telefone <span class="opcional">opcional</span></label>
                <input id="em-telefone" formControlName="telefone" mascara="telefone" placeholder="(00) 00000-0000" class="nums" />
                <app-erro-campo [controle]="form.get('telefone')" mensagem="Informe o DDD e o número." />
              </div>
            </div>
          </section>

          <section class="secao-form">
            <div class="sobre">
              <h2><mat-icon>location_on</mat-icon> Endereço</h2>
              <p>O código IBGE define o município do prestador.</p>
            </div>
            <div class="corpo">
              <app-campos-endereco [grupo]="$any(form.get('endereco'))" prefixo="em-end" />
            </div>
          </section>

          <section class="secao-form">
            <div class="sobre">
              <h2><mat-icon>account_balance</mat-icon> Regime tributário</h2>
              <p>Enquadramento informado na DPS.</p>
            </div>
            <div class="corpo grade">
              <div class="campo c-6">
                <label for="em-simples">Simples Nacional</label>
                <select id="em-simples" formControlName="opcaoSimplesNacional">
                  @for (o of simples; track o.valor) {
                    <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                  }
                </select>
              </div>
              <div class="campo c-6">
                <label for="em-apuracao">Regime de apuração (ME/EPP)</label>
                <select id="em-apuracao" formControlName="regimeApuracaoSimples">
                  @for (o of apuracao; track o.valor) {
                    <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                  }
                </select>
              </div>
              <div class="campo c-6">
                <label for="em-especial">Regime especial de tributação</label>
                <select id="em-especial" formControlName="regimeEspecialTributacao">
                  @for (o of regimeEspecial; track o.valor) {
                    <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                  }
                </select>
              </div>
              <div class="campo c-6">
                <label for="em-totais">Totais aproximados de tributos</label>
                <select id="em-totais" formControlName="totaisTributos">
                  @for (o of totais; track o.valor) {
                    <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                  }
                </select>
                <small>Lei 12.741/2012.</small>
              </div>
              @if (form.get('totaisTributos')!.value === 'PercentualSimplesNacional') {
                <div class="campo c-6">
                  <label for="em-percentual">Percentual aproximado (%)</label>
                  <input id="em-percentual" formControlName="percentualTributosSimples" type="number" step="0.01" min="0" max="99.99" />
                </div>
              }
            </div>
          </section>

          <section class="secao-form">
            <div class="sobre">
              <h2><mat-icon>tag</mat-icon> Numeração da DPS</h2>
              <p>Cada nota recebe série e número uma única vez; reenvios usam o mesmo número.</p>
            </div>
            <div class="corpo grade">
              <div class="campo c-4">
                <label for="em-serie">Série</label>
                <input id="em-serie" formControlName="serieDps" mascara="digitos" maxlength="5" class="nums" />
                <small>1 a 49999 para aplicativo próprio.</small>
              </div>
              <div class="campo c-4">
                <label for="em-numero">Próximo número</label>
                <input id="em-numero" formControlName="proximoNumeroDps" type="number" min="1" />
              </div>
              <div class="campo c-4">
                <label for="em-data">Data de competência</label>
                <select id="em-data" formControlName="regraDataCompetencia">
                  @for (o of regrasData; track o.valor) {
                    <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                  }
                </select>
              </div>
            </div>
          </section>

          <section class="secao-form">
            <div class="sobre">
              <h2><mat-icon>verified_user</mat-icon> Ambiente e certificado</h2>
              <p>Definidos no servidor; não podem ser alterados por esta tela.</p>
            </div>
            <div class="corpo">
              <ul class="estado">
                <li>
                  <mat-icon class="sim">science</mat-icon>
                  <div>
                    <strong>Ambiente</strong>
                    <span>{{ sistema() ? (sistema()!.simulacao ? 'Simulação — nenhuma nota tem validade fiscal' : 'Homologação da NFS-e Nacional (Produção Restrita) — sem validade jurídica') : '—' }}</span>
                  </div>
                </li>
                <li>
                  <mat-icon [class.ok]="sistema()?.certificadoConfigurado">{{ sistema()?.certificadoConfigurado ? 'verified' : 'key_off' }}</mat-icon>
                  <div>
                    <strong>Certificado A1</strong>
                    <span>
                      {{ sistema()?.certificadoConfigurado ? 'Configurado no servidor' : 'Não configurado' }}.
                      O arquivo e a senha ficam só no servidor e nunca passam por esta tela.
                    </span>
                  </div>
                </li>
              </ul>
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
          <button mat-flat-button type="submit" [disabled]="salvando()">Salvar</button>
        </div>
      </form>

      <section class="cartao limpeza" aria-labelledby="titulo-limpeza">
        <div class="secoes">
          <div class="secao-form">
            <div class="sobre">
              <h2 id="titulo-limpeza"><mat-icon>delete_sweep</mat-icon> Apagar dados de teste</h2>
              <p>Para recomeçar do zero depois dos testes.</p>
            </div>
            <div class="corpo acao-limpeza">
              <p>
                Apaga clientes, serviços, recorrências, meses e notas, com o histórico de envio. O emissor, a numeração
                da DPS e os usuários continuam como estão.
              </p>
              <button mat-stroked-button type="button" class="perigo" (click)="apagarDados()">
                <mat-icon>delete_forever</mat-icon> Apagar dados…
              </button>
            </div>
          </div>
        </div>
      </section>
    </div>
  `,
  styles: `
    .limpeza {
      margin-top: 24px;
      padding: 8px 24px;
    }
    .acao-limpeza {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: 12px;
      p {
        margin: 0;
        color: var(--texto-2);
        font-size: 13px;
      }
    }
    .perigo {
      --mat-button-outlined-label-text-color: var(--erro);
      --mat-button-outlined-outline-color: var(--erro);
    }
    .formulario {
      padding: 8px 24px 20px;
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .estado {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 14px;
      li {
        display: flex;
        gap: 12px;
        align-items: flex-start;
      }
      .mat-icon {
        font-size: 20px;
        width: 20px;
        height: 20px;
        margin-top: 1px;
        color: var(--texto-3);
        &.sim {
          color: var(--sim);
        }
        &.ok {
          color: var(--sucesso);
        }
      }
      div {
        display: flex;
        flex-direction: column;
      }
      strong {
        font-weight: 500;
      }
      span {
        color: var(--texto-2);
        font-size: 13px;
      }
    }
  `,
})
export class EmissorPagina implements OnInit {
  private readonly api = inject(Api);
  private readonly el = inject(ElementRef<HTMLElement>);
  private readonly fb = inject(FormBuilder);
  private readonly snack = inject(MatSnackBar);
  private readonly dialog = inject(MatDialog);
  protected readonly emissor = signal<Emissor | null>(null);
  protected readonly sistema = signal<Sistema | null>(null);
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);
  protected readonly dataHora = dataHoraBr;
  protected readonly simples = OPCOES_SIMPLES;
  protected readonly apuracao = OPCOES_APURACAO;
  protected readonly regimeEspecial = OPCOES_REGIME_ESPECIAL;
  protected readonly regrasData = OPCOES_DATA_COMPETENCIA;
  protected readonly totais = OPCOES_TOTAIS_TRIBUTOS;

  protected readonly form = this.fb.group({
    razaoSocial: ['', Validators.required],
    nomeFantasia: [''],
    cnpj: ['', [Validators.required, validarCnpj]],
    inscricaoMunicipal: [''],
    email: ['', Validators.email],
    telefone: ['', Validators.minLength(10)],
    endereco: enderecoDoEmissor(this.fb),
    opcaoSimplesNacional: ['NaoInformado'],
    regimeApuracaoSimples: ['NaoInformado'],
    regimeEspecialTributacao: ['NaoInformado'],
    serieDps: ['1', Validators.required],
    proximoNumeroDps: [1, [Validators.required, Validators.min(1)]],
    regraDataCompetencia: ['NaoDefinida'],
    totaisTributos: ['NaoInformado'],
    percentualTributosSimples: [null as number | null],
  });

  ngOnInit(): void {
    this.api.sistema().subscribe((s) => this.sistema.set(s));
    this.api.emissor().subscribe((e) => this.preencher(e));
  }

  private preencher(e: Emissor): void {
    this.emissor.set(e);
    this.form.setControl('endereco', enderecoDoEmissor(this.fb, e.endereco));
    this.form.patchValue({ ...e, endereco: undefined } as never);
  }

  protected salvar(): void {
    if (!conferirFormulario(this.form, this.el.nativeElement)) {
      this.erros.set(['Confira os campos destacados.']);
      return;
    }
    this.salvando.set(true);
    this.erros.set([]);
    const v = limpar(this.form.getRawValue());
    this.api.salvarEmissor({ ...(v as object), endereco: v.endereco ?? {}, proximoNumeroDps: Number(v.proximoNumeroDps) } as never).subscribe({
      next: (e) => {
        this.preencher(e);
        this.salvando.set(false);
        this.snack.open('Emissor salvo.');
      },
      error: (err) => {
        const m = mensagemErro(err);
        this.erros.set([m.titulo, ...m.erros]);
        this.salvando.set(false);
      },
    });
  }

  protected apagarDados(): void {
    this.dialog
      .open(ApagarDadosDialog, { width: '520px', autoFocus: 'dialog' })
      .afterClosed()
      .subscribe((r) => {
        if (r) this.snack.open(`Dados de teste apagados: ${r.notas} ${r.notas === 1 ? 'nota' : 'notas'}. O emissor foi mantido.`);
      });
  }
}

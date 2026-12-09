import { Component, computed, effect, ElementRef, input, signal, viewChild } from '@angular/core';
import { AbstractControl, FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { competenciaAtual, deslocarMes, nomeMes } from '../core/formato';
import { aplicarVariaveis, MesAno, temVariavel, valorVariavel, VARIAVEIS } from '../core/variaveis';

let sequencia = 0;

export const DICA_VARIAVEIS =
  'Variáveis como {mes_referencia} viram o mês de cada nota na emissão, então o texto não precisa ser editado todo mês.';

/**
 * Campo de texto da nota que aceita variáveis de mês.
 * O botão "Inserir variável" coloca a variável no ponto do cursor e a prévia mostra como o texto sai na nota.
 */
@Component({
  selector: 'app-texto-variavel',
  imports: [ReactiveFormsModule, MatCheckboxModule, MatIconModule, MatMenuModule],
  template: `
    <div class="campo">
      <div class="rotulo-linha">
        <label [for]="id">
          {{ rotulo() }}
          @if (opcional()) {
            <span class="opcional">opcional</span>
          }
        </label>
        <button
          type="button"
          class="inserir"
          [matMenuTriggerFor]="menu"
          [matMenuTriggerRestoreFocus]="false"
          (menuOpened)="lembrarCursor()"
          (menuClosed)="devolverFoco()"
        >
          <mat-icon>data_object</mat-icon>
          Inserir variável
        </button>
      </div>
      <textarea
        #area
        [id]="id"
        [formControl]="controleForm()"
        [rows]="linhas()"
        [placeholder]="placeholder()"
        (focus)="focado = true"
      ></textarea>
      @if (comVariavel()) {
        <div class="previa" aria-live="polite">
          <div class="previa-topo">
            <mat-icon>visibility</mat-icon>
            Na nota emitida em {{ rotuloMes(emissaoEfetiva()) }}, serviço de {{ rotuloMes(referenciaEfetiva()) }}:
          </div>
          <p>
            @for (t of trechos(); track $index) {
              @if (t.variavel) {
                <mark [title]="t.variavel">{{ t.texto }}</mark>
              } @else {
                {{ t.texto }}
              }
            }
          </p>
        </div>
      }
      @if (mostrarDica()) {
        <small>{{ dica() ?? dicaPadrao }}</small>
      }
    </div>

    <mat-menu #menu="matMenu" xPosition="before" class="menu-largo">
      <div class="grupo-menu">Mês do serviço prestado</div>
      @for (v of doServico; track v.token) {
        <button mat-menu-item type="button" (click)="inserir(v.token)">
          <span class="item-var">
            <span class="nome">{{ v.nome }}</span>
            <span class="chave">{{ chave(v.token) }}</span>
          </span>
          <span class="exemplo">{{ exemplo(v.token) }}</span>
        </button>
      }
      <div class="grupo-menu">Mês de emissão da nota</div>
      @for (v of daEmissao; track v.token) {
        <button mat-menu-item type="button" (click)="inserir(v.token)">
          <span class="item-var">
            <span class="nome">{{ v.nome }}</span>
            <span class="chave">{{ chave(v.token) }}</span>
          </span>
          <span class="exemplo">{{ exemplo(v.token) }}</span>
        </button>
      }
      <div class="rodape-menu" (click)="$event.stopPropagation()" (keydown)="$event.stopPropagation()" role="presentation">
        <mat-checkbox [checked]="maiusculas()" (change)="maiusculas.set($event.checked)">Em MAIÚSCULAS</mat-checkbox>
      </div>
    </mat-menu>
  `,
  styles: `
    :host {
      display: block;
      min-width: 0;
    }
    .inserir {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      height: 24px;
      padding: 0 8px 0 6px;
      border: 1px solid var(--borda);
      border-radius: 6px;
      background: #fff;
      color: var(--texto-2);
      font: inherit;
      font-size: 12px;
      font-weight: 500;
      cursor: pointer;
      .mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
      }
      &:hover {
        border-color: var(--borda-forte);
        color: var(--texto);
      }
      &:focus-visible {
        outline: 2px solid var(--primaria);
        outline-offset: 1px;
      }
    }
    .previa {
      border: 1px solid var(--borda);
      border-radius: var(--raio);
      background: #fafbfc;
      padding: 8px 12px 10px;
      .previa-topo {
        display: flex;
        align-items: center;
        gap: 6px;
        font-size: 12px;
        color: var(--texto-2);
        .mat-icon {
          font-size: 15px;
          width: 15px;
          height: 15px;
        }
      }
      p {
        margin: 4px 0 0;
        white-space: pre-wrap;
        overflow-wrap: anywhere;
      }
      mark {
        background: var(--primaria-suave);
        color: var(--primaria-forte);
        border-radius: 4px;
        padding: 0 3px;
        font-weight: 500;
      }
    }
    .item-var {
      display: flex;
      flex-direction: column;
      line-height: 1.25;
      .chave {
        font-family: ui-monospace, 'SFMono-Regular', Menlo, Consolas, monospace;
        font-size: 11.5px;
        color: var(--texto-3);
      }
    }
    .exemplo {
      margin-left: auto;
      padding-left: 16px;
      color: var(--texto-2);
      font-size: 13px;
      white-space: nowrap;
    }
    .rodape-menu {
      border-top: 1px solid var(--borda);
      margin-top: 6px;
      padding: 4px 6px 0;
    }
  `,
})
export class TextoVariavel {
  readonly controle = input.required<AbstractControl | null>();
  readonly rotulo = input.required<string>();
  readonly opcional = input(false);
  readonly linhas = input(3);
  readonly placeholder = input('');
  readonly dica = input<string | null>(null);
  /** Mostra a explicação curta das variáveis abaixo do campo. */
  readonly mostrarDica = input(true);
  /** Mês de emissão usado na prévia; padrão: mês atual. */
  readonly emissao = input<MesAno | null>(null);
  /** Mês do serviço usado na prévia; padrão: mês anterior ao da emissão. */
  readonly referencia = input<MesAno | null>(null);

  protected readonly id = `texto-variavel-${++sequencia}`;
  protected readonly dicaPadrao = DICA_VARIAVEIS;
  protected readonly doServico = VARIAVEIS.filter((v) => v.grupo === 'servico');
  protected readonly daEmissao = VARIAVEIS.filter((v) => v.grupo === 'emissao');
  protected readonly maiusculas = signal(false);
  protected focado = false;

  private readonly area = viewChild.required<ElementRef<HTMLTextAreaElement>>('area');
  private readonly valor = signal('');
  private cursor: [number, number] | null = null;
  private posicao: number | null = null;

  protected readonly controleForm = computed(() => this.controle() as FormControl);
  protected readonly emissaoEfetiva = computed(() => this.emissao() ?? competenciaAtual());
  protected readonly referenciaEfetiva = computed(() => {
    const e = this.emissaoEfetiva();
    return this.referencia() ?? deslocarMes(e.ano, e.mes, -1);
  });
  protected readonly comVariavel = computed(() => temVariavel(this.valor()));
  protected readonly trechos = computed(() => aplicarVariaveis(this.valor(), this.emissaoEfetiva(), this.referenciaEfetiva()));

  constructor() {
    effect((limpar) => {
      const c = this.controle();
      if (!c) return;
      this.valor.set(c.value ?? '');
      const s = c.valueChanges.subscribe((v) => this.valor.set(v ?? ''));
      limpar(() => s.unsubscribe());
    });
  }

  protected chave(token: string): string {
    return `{${this.maiusculas() ? token.toUpperCase() : token}}`;
  }

  protected exemplo(token: string): string {
    return valorVariavel(this.maiusculas() ? token.toUpperCase() : token, this.emissaoEfetiva(), this.referenciaEfetiva()) ?? '';
  }

  protected rotuloMes(m: MesAno): string {
    return `${nomeMes(m.mes)}/${m.ano}`;
  }

  protected lembrarCursor(): void {
    const a = this.area().nativeElement;
    // Sem foco anterior, a variável entra no fim do texto.
    this.cursor = this.focado ? [a.selectionStart, a.selectionEnd] : null;
  }

  protected inserir(token: string): void {
    const c = this.controle();
    if (!c || c.disabled) return;
    const atual: string = c.value ?? '';
    const [i, f] = this.cursor ?? [atual.length, atual.length];
    const antes = atual.slice(0, i);
    const depois = atual.slice(f);
    // Separa a variável do texto vizinho, exceto junto de espaço ou pontuação de abertura/fechamento.
    const espacoAntes = antes && !/[\s(\[/–—-]$/u.test(antes) ? ' ' : '';
    const espacoDepois = depois && !/^[\s)\].,;:/!?–—-]/u.test(depois) ? ' ' : '';
    const trecho = `${espacoAntes}${this.chave(token)}${espacoDepois}`;
    c.setValue(antes + trecho + depois);
    c.markAsDirty();
    this.posicao = antes.length + trecho.length;
    this.cursor = [this.posicao, this.posicao];
  }

  protected devolverFoco(): void {
    const pos = this.posicao;
    this.posicao = null;
    if (pos === null) return;
    setTimeout(() => {
      const a = this.area().nativeElement;
      a.focus();
      a.setSelectionRange(pos, pos);
    });
  }
}

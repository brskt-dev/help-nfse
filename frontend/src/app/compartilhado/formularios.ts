import { Component, input } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { DadosServico, DadosTomador, Endereco } from '../core/modelos';
import { OPCOES_TRIBUTACAO } from '../core/rotulos';
import { MesAno } from '../core/variaveis';
import { TextoVariavel } from './texto-variavel';

export function formEndereco(fb: FormBuilder, e?: Endereco | null): FormGroup {
  return fb.group({
    cep: [e?.cep ?? ''],
    logradouro: [e?.logradouro ?? ''],
    numero: [e?.numero ?? ''],
    complemento: [e?.complemento ?? ''],
    bairro: [e?.bairro ?? ''],
    codigoMunicipio: [e?.codigoMunicipio ?? '', Validators.pattern(/^\d{7}$/)],
    nomeMunicipio: [e?.nomeMunicipio ?? ''],
    uf: [e?.uf ?? '', Validators.maxLength(2)],
  });
}

export function formTomador(fb: FormBuilder, t?: DadosTomador | null): FormGroup {
  return fb.group({
    documento: [t?.documento ?? '', Validators.required],
    nome: [t?.nome ?? '', Validators.required],
    email: [t?.email ?? '', Validators.email],
    telefone: [t?.telefone ?? ''],
    inscricaoMunicipal: [t?.inscricaoMunicipal ?? ''],
    endereco: formEndereco(fb, t?.endereco),
  });
}

export function formServico(fb: FormBuilder, s?: DadosServico | null, municipioPadrao?: string | null): FormGroup {
  return fb.group({
    descricao: [s?.descricao ?? '', [Validators.required, Validators.maxLength(2000)]],
    codigoTributacaoNacional: [s?.codigoTributacaoNacional ?? '', Validators.pattern(/^\d{6}$/)],
    codigoTributacaoMunicipal: [s?.codigoTributacaoMunicipal ?? ''],
    codigoNbs: [s?.codigoNbs ?? ''],
    codigoMunicipioPrestacao: [s?.codigoMunicipioPrestacao ?? municipioPadrao ?? '', Validators.pattern(/^\d{7}$/)],
    tributacaoIssqn: [s?.tributacaoIssqn ?? 'NaoInformado'],
    aliquotaIss: [s?.aliquotaIss ?? null, [Validators.min(0), Validators.max(100)]],
    issRetido: [s?.issRetido ?? false],
    cstIbsCbs: [s?.cstIbsCbs ?? '', Validators.pattern(/^\d{3}$/)],
    classificacaoTributariaIbsCbs: [s?.classificacaoTributariaIbsCbs ?? '', Validators.pattern(/^\d{6}$/)],
    indicadorOperacaoIbsCbs: [s?.indicadorOperacaoIbsCbs ?? '', Validators.pattern(/^\d{6}$/)],
    informacoesComplementares: [s?.informacoesComplementares ?? ''],
  });
}

/** Campos de endereço (emissor e tomador). */
@Component({
  selector: 'app-campos-endereco',
  imports: [ReactiveFormsModule],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <div class="campo c-3">
        <label [for]="p + 'cep'">CEP</label>
        <input [id]="p + 'cep'" formControlName="cep" inputmode="numeric" autocomplete="postal-code" />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'logradouro'">Logradouro</label>
        <input [id]="p + 'logradouro'" formControlName="logradouro" />
      </div>
      <div class="campo c-3">
        <label [for]="p + 'numero'">Número</label>
        <input [id]="p + 'numero'" formControlName="numero" />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'complemento'">Complemento</label>
        <input [id]="p + 'complemento'" formControlName="complemento" />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'bairro'">Bairro</label>
        <input [id]="p + 'bairro'" formControlName="bairro" />
      </div>
      <div class="campo c-5">
        <label [for]="p + 'municipio'">Município</label>
        <input [id]="p + 'municipio'" formControlName="nomeMunicipio" />
      </div>
      <div class="campo c-2">
        <label [for]="p + 'uf'">UF</label>
        <input [id]="p + 'uf'" formControlName="uf" maxlength="2" style="text-transform: uppercase" />
      </div>
      <div class="campo c-5">
        <label [for]="p + 'ibge'">Código IBGE do município</label>
        <input [id]="p + 'ibge'" formControlName="codigoMunicipio" maxlength="7" inputmode="numeric" placeholder="7 dígitos" />
      </div>
    </div>
  `,
})
export class CamposEndereco {
  readonly grupo = input.required<FormGroup>();
  /** Prefixo dos ids, para não repetir ids quando há mais de um endereço na tela. */
  readonly prefixo = input('end');
  protected get p(): string {
    return this.prefixo() + '-';
  }
}

@Component({
  selector: 'app-campos-tomador',
  imports: [ReactiveFormsModule, MatIconModule, CamposEndereco],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <div class="campo c-4">
        <label for="tom-documento">CPF ou CNPJ</label>
        <input id="tom-documento" formControlName="documento" autocomplete="off" />
      </div>
      <div class="campo c-8">
        <label for="tom-nome">Nome ou razão social</label>
        <input id="tom-nome" formControlName="nome" autocomplete="off" />
      </div>
      <div class="campo c-5">
        <label for="tom-email">E-mail <span class="opcional">opcional</span></label>
        <input id="tom-email" formControlName="email" type="email" autocomplete="off" />
      </div>
      <div class="campo c-3">
        <label for="tom-telefone">Telefone <span class="opcional">opcional</span></label>
        <input id="tom-telefone" formControlName="telefone" inputmode="tel" autocomplete="off" />
      </div>
      <div class="campo c-4">
        <label for="tom-im">Inscrição municipal <span class="opcional">opcional</span></label>
        <input id="tom-im" formControlName="inscricaoMunicipal" autocomplete="off" />
      </div>
    </div>
    <details class="expansivel" [open]="temEndereco()">
      <summary>
        <mat-icon class="seta">chevron_right</mat-icon>
        <span>Endereço</span>
        <span class="opcional">opcional</span>
      </summary>
      <div class="dentro">
        <app-campos-endereco [grupo]="$any(grupo().get('endereco'))" prefixo="tom-end" />
      </div>
    </details>
  `,
  styles: `
    .expansivel {
      margin-top: 16px;
      border: 1px solid var(--borda);
      border-radius: var(--raio);
      summary {
        display: flex;
        align-items: center;
        gap: 6px;
        padding: 9px 12px;
        cursor: pointer;
        font-size: 13px;
        font-weight: 500;
        list-style: none;
        border-radius: var(--raio);
        &::-webkit-details-marker {
          display: none;
        }
        &:hover {
          background: #fafbfc;
        }
        &:focus-visible {
          outline: 2px solid var(--primaria);
          outline-offset: -2px;
        }
        .seta {
          font-size: 18px;
          width: 18px;
          height: 18px;
          color: var(--texto-3);
          transition: transform 0.15s;
        }
        .opcional {
          font-weight: 400;
          color: var(--texto-3);
        }
      }
      &[open] summary .seta {
        transform: rotate(90deg);
      }
      .dentro {
        padding: 4px 12px 14px;
        container-type: inline-size;
      }
    }
  `,
})
export class CamposTomador {
  readonly grupo = input.required<FormGroup>();
  protected temEndereco(): boolean {
    const e = this.grupo().get('endereco')?.value as Endereco | undefined;
    return !!e && Object.values(e).some((v) => !!v);
  }
}

@Component({
  selector: 'app-campos-servico',
  imports: [ReactiveFormsModule, MatCheckboxModule, TextoVariavel],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <app-texto-variavel
        class="c-12"
        [controle]="grupo().get('descricao')"
        rotulo="Descrição do serviço"
        [linhas]="3"
        [emissao]="emissao()"
        [referencia]="referencia()"
        [mostrarDica]="mostrarDicaVariaveis()"
      />

      <div class="campo c-4">
        <label for="srv-ctn">Código de tributação nacional</label>
        <input id="srv-ctn" formControlName="codigoTributacaoNacional" maxlength="6" inputmode="numeric" placeholder="6 dígitos" />
      </div>
      <div class="campo c-4">
        <label for="srv-nbs">Código NBS</label>
        <input id="srv-nbs" formControlName="codigoNbs" inputmode="numeric" />
      </div>
      <div class="campo c-4">
        <label for="srv-ctm">Código municipal <span class="opcional">opcional</span></label>
        <input id="srv-ctm" formControlName="codigoTributacaoMunicipal" />
      </div>
      <div class="campo c-4">
        <label for="srv-municipio">Município da prestação (IBGE)</label>
        <input id="srv-municipio" formControlName="codigoMunicipioPrestacao" maxlength="7" inputmode="numeric" placeholder="7 dígitos" />
      </div>
      <div class="campo c-4">
        <label for="srv-trib">Tributação do ISSQN</label>
        <select id="srv-trib" formControlName="tributacaoIssqn">
          @for (o of tributacao; track o.valor) {
            <option [ngValue]="o.valor">{{ o.rotulo }}</option>
          }
        </select>
      </div>
      <div class="campo c-4">
        <label for="srv-aliquota">Alíquota do ISS (%)</label>
        <input id="srv-aliquota" formControlName="aliquotaIss" type="number" step="0.01" min="0" max="100" />
      </div>
      @if (mostrarIssRetido()) {
        <div class="c-12">
          <mat-checkbox formControlName="issRetido">ISS retido pelo tomador</mat-checkbox>
        </div>
      }

      <div class="divisor c-12">
        <strong>IBS e CBS</strong>
        <span>Classificação da Reforma Tributária enviada na DPS. Os valores são apurados pelo sistema nacional.</span>
      </div>
      <div class="campo c-4">
        <label for="srv-cst">CST</label>
        <input id="srv-cst" formControlName="cstIbsCbs" maxlength="3" inputmode="numeric" placeholder="3 dígitos" />
      </div>
      <div class="campo c-4">
        <label for="srv-cclass">Classificação (cClassTrib)</label>
        <input id="srv-cclass" formControlName="classificacaoTributariaIbsCbs" maxlength="6" inputmode="numeric" placeholder="6 dígitos" />
      </div>
      <div class="campo c-4">
        <label for="srv-ind">Indicador da operação</label>
        <input id="srv-ind" formControlName="indicadorOperacaoIbsCbs" maxlength="6" inputmode="numeric" placeholder="6 dígitos" />
      </div>

      <app-texto-variavel
        class="c-12"
        [controle]="grupo().get('informacoesComplementares')"
        rotulo="Informações complementares"
        [opcional]="true"
        [linhas]="2"
        [emissao]="emissao()"
        [referencia]="referencia()"
        [mostrarDica]="false"
      />
    </div>
  `,
  styles: `
    .divisor {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding-top: 16px;
      margin-top: 4px;
      border-top: 1px solid var(--borda);
      strong {
        font-size: 13px;
        font-weight: 600;
      }
      span {
        font-size: 12px;
        color: var(--texto-2);
      }
    }
  `,
})
export class CamposServico {
  readonly grupo = input.required<FormGroup>();
  /** No cadastro de serviço a retenção não se aplica: ela é definida no cliente. */
  readonly mostrarIssRetido = input(true);
  readonly mostrarDicaVariaveis = input(true);
  /** Meses usados na prévia das variáveis (padrão: mês atual e o anterior). */
  readonly emissao = input<MesAno | null>(null);
  readonly referencia = input<MesAno | null>(null);
  protected readonly tributacao = OPCOES_TRIBUTACAO;
}

/** Converte o valor do formulário para o DTO, transformando textos vazios em null. */
export function limpar<T>(v: T): T {
  if (v === '' || v === undefined) return null as T;
  if (Array.isArray(v)) return v.map(limpar) as T;
  if (v && typeof v === 'object') {
    return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, limpar(x)])) as T;
  }
  return v;
}
